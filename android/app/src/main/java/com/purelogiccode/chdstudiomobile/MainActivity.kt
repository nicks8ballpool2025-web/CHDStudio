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
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContent {
            val selectedFiles = remember { mutableStateListOf<Uri>() }
            val picker = rememberLauncherForActivityResult(
                ActivityResultContracts.OpenMultipleDocuments()
            ) { uris ->
                uris.forEach { uri ->
                    runCatching {
                        contentResolver.takePersistableUriPermission(uri, Intent.FLAG_GRANT_READ_URI_PERMISSION)
                    }
                    if (uri !in selectedFiles) selectedFiles.add(uri)
                }
            }
            MaterialTheme {
                Surface(modifier = Modifier.fillMaxSize(), color = MaterialTheme.colorScheme.background) {
                    Column(
                        modifier = Modifier.fillMaxSize().padding(20.dp),
                        verticalArrangement = Arrangement.spacedBy(16.dp)
                    ) {
                        Text("CHD Studio Mobile", style = MaterialTheme.typography.headlineMedium)
                        Text("Disc image conversion • Android edition")
                        Card(modifier = Modifier.fillMaxWidth()) {
                            Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                                Text("Import source files", style = MaterialTheme.typography.titleMedium)
                                Text("Choose cue, iso, img, ccd, mds, pbp, cso, isz or ecm files.")
                                Button(onClick = { picker.launch(arrayOf("*/*")) }) { Text("Choose files") }
                            }
                        }
                        Text("Selected files (${selectedFiles.size})", style = MaterialTheme.typography.titleMedium)
                        if (selectedFiles.isEmpty()) Text("No files selected yet.")
                        else LazyColumn(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                            items(selectedFiles) { uri ->
                                Card(Modifier.fillMaxWidth()) {
                                    Text(uri.lastPathSegment ?: uri.toString(), Modifier.padding(12.dp))
                                }
                            }
                        }
                        Text(
                            "Conversion, verification, extraction and CHD browsing are not yet implemented in this Android starter.",
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.secondary
                        )
                    }
                }
            }
        }
    }
}
