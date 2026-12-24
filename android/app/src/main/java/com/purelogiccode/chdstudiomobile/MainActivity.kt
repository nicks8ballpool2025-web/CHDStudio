package com.purelogiccode.chdstudiomobile

import android.content.Intent
import android.net.Uri
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContent {
            var cueUri by remember { mutableStateOf<Uri?>(null) }
            var binUri by remember { mutableStateOf<Uri?>(null) }
            var cueLabel by remember { mutableStateOf("No CUE selected") }
            var binLabel by remember { mutableStateOf("No BIN selected") }
            var status by remember { mutableStateOf("Choose a PlayStation CUE sheet and its matching BIN file.") }
            var busy by remember { mutableStateOf(false) }
            val scope = rememberCoroutineScope()

            fun keep(uri: Uri) {
                runCatching { contentResolver.takePersistableUriPermission(uri, Intent.FLAG_GRANT_READ_URI_PERMISSION) }
            }
            val cuePicker = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri ->
                if (uri != null) { keep(uri); cueUri = uri; cueLabel = uri.lastPathSegment ?: "CUE selected"; status = "CUE selected." }
            }
            val binPicker = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri ->
                if (uri != null) { keep(uri); binUri = uri; binLabel = uri.lastPathSegment ?: "BIN selected"; status = "BIN selected." }
            }
            val outputPicker = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("application/octet-stream")) { outputUri ->
                if (outputUri != null) {
                    val selectedCue = cueUri
                    val selectedBin = binUri
                    if (selectedCue == null || selectedBin == null) {
                        status = "Select both the CUE and BIN files first."
                    } else {
                        busy = true
                        status = "Converting data track to ISO…"
                        scope.launch {
                            val result = withContext(Dispatchers.IO) {
                                runCatching {
                                    val cueText = contentResolver.openInputStream(selectedCue)?.bufferedReader(Charsets.UTF_8)?.use { it.readText() }
                                        ?: error("Could not read the CUE file.")
                                    val input = contentResolver.openInputStream(selectedBin) ?: error("Could not open the BIN file.")
                                    val output = contentResolver.openOutputStream(outputUri) ?: error("Could not create the ISO file.")
                                    input.use { source -> output.use { destination ->
                                        CueToIsoConverter.convert(cueText, binLabel, source, destination)
                                    } }
                                }
                            }
                            busy = false
                            status = result.fold(
                                { "ISO conversion complete. The first supported data track was saved. Audio tracks are not included in ISO files." },
                                { "Conversion failed: ${it.message ?: "unknown error"}" }
                            )
                        }
                    }
                }
            }

            MaterialTheme {
                Surface(modifier = Modifier.fillMaxSize(), color = MaterialTheme.colorScheme.background) {
                    Column(
                        modifier = Modifier.fillMaxSize().padding(20.dp),
                        verticalArrangement = Arrangement.spacedBy(14.dp)
                    ) {
                        Text("CHD Studio Mobile", style = MaterialTheme.typography.headlineMedium)
                        Text("PlayStation disc-image tools")
                        Card(modifier = Modifier.fillMaxWidth()) {
                            Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                                Text("CUE / BIN → ISO", style = MaterialTheme.typography.titleLarge)
                                Text("Extracts the first Mode 1 or Mode 2 Form 1 data track as a 2048-byte-per-sector ISO. Audio tracks are excluded.")
                                Button(onClick = { cuePicker.launch(arrayOf("application/octet-stream", "text/plain", "*/*")) }, enabled = !busy) { Text("Choose CUE sheet") }
                                Text(cueLabel, style = MaterialTheme.typography.bodySmall)
                                Button(onClick = { binPicker.launch(arrayOf("application/octet-stream", "*/*")) }, enabled = !busy) { Text("Choose matching BIN file") }
                                Text(binLabel, style = MaterialTheme.typography.bodySmall)
                                Button(
                                    onClick = { outputPicker.launch((cueLabel.substringAfterLast('/').substringBeforeLast('.', "disc")) + ".iso") },
                                    enabled = !busy && cueUri != null && binUri != null
                                ) { Text(if (busy) "Converting…" else "Convert data track to ISO") }
                            }
                        }
                        Text(status, style = MaterialTheme.typography.bodyMedium)
                        Text("Current support: single-BIN CUE images with MODE1/2048, MODE1/2352 or MODE2/2352 Form 1 data tracks. Split-BIN sheets and CHD decoding are not implemented yet.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.secondary)
                    }
                }
            }
        }
    }
}
