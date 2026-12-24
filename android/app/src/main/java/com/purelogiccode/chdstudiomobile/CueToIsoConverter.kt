package com.purelogiccode.chdstudiomobile

import java.io.BufferedInputStream
import java.io.InputStream
import java.io.OutputStream

/**
 * Extracts the first PlayStation-compatible data track from a single-BIN CUE image.
 * Audio tracks are deliberately excluded from ISO output.
 */
object CueToIsoConverter {
    private data class Track(val number: Int, val type: String, val file: String, var index00: Long? = null, var index01: Long? = null)

    fun convert(cueText: String, binName: String, input: InputStream, output: OutputStream, progress: (Long, Long) -> Unit = { _, _ -> }) {
        val tracks = mutableListOf<Track>()
        var currentFile: String? = null
        var current: Track? = null
        for (raw in cueText.lineSequence()) {
            val line = raw.trim()
            val fileMatch = Regex("""(?i)^FILE\\s+"([^"]+)"\\s+\\S+""").find(line)
            if (fileMatch != null) { currentFile = fileMatch.groupValues[1]; current = null; continue }
            val trackMatch = Regex("""(?i)^TRACK\\s+(\\d+)\\s+(\\S+)""").find(line)
            if (trackMatch != null) {
                val file = currentFile ?: error("CUE TRACK appears before FILE.")
                current = Track(trackMatch.groupValues[1].toInt(), trackMatch.groupValues[2].uppercase(), file)
                tracks += current
                continue
            }
            val indexMatch = Regex("""(?i)^INDEX\\s+(00|01)\\s+(\\d{2}):(\\d{2}):(\\d{2})""").find(line)
            if (indexMatch != null && current != null) {
                val frame = (indexMatch.groupValues[2].toLong() * 60 + indexMatch.groupValues[3].toLong()) * 75 + indexMatch.groupValues[4].toLong()
                if (indexMatch.groupValues[1] == "00") current.index00 = frame else current.index01 = frame
            }
        }
        require(tracks.isNotEmpty()) { "The CUE sheet contains no tracks." }
        val data = tracks.firstOrNull { it.type.startsWith("MODE1/") || it.type.startsWith("MODE2/") }
            ?: error("No supported data track was found in this CUE sheet.")
        require(data.file.substringAfterLast('/').equals(binName.substringAfterLast('/'), true)) {
            "This first version supports a single BIN file. The CUE references '${data.file}'. Select that BIN file."
        }
        val start = data.index01 ?: error("The data track has no INDEX 01 position.")
        val next = tracks.filter { it.file == data.file && it.number > data.number }
            .mapNotNull { it.index00 ?: it.index01 }.filter { it > start }.minOrNull()
        val sectorSize = when (data.type) {
            "MODE1/2048" -> 2048
            "MODE1/2352", "MODE2/2352" -> 2352
            else -> error("Unsupported data track type: ${data.type}.")
        }
        val source = BufferedInputStream(input, 1024 * 1024)
        val skipBytes = start * sectorSize
        var skipped = 0L
        while (skipped < skipBytes) {
            val n = source.skip(skipBytes - skipped)
            if (n <= 0) { if (source.read() < 0) error("BIN file ends before the data track starts."); skipped++ } else skipped += n
        }
        val totalSectors = if (next != null) next - start else {
            // If no later track boundary is declared, consume to EOF.
            -1L
        }
        val raw = ByteArray(sectorSize)
        val cooked = ByteArray(2048)
        var sector = 0L
        while (totalSectors < 0 || sector < totalSectors) {
            var got = 0
            while (got < raw.size) {
                val n = source.read(raw, got, raw.size - got)
                if (n < 0) break
                got += n
            }
            if (got == 0) break
            require(got == sectorSize) { "BIN ends with a partial sector at sector $sector." }
            val offset = when (data.type) {
                "MODE1/2048" -> 0
                "MODE1/2352" -> {
                    require(raw[15].toInt() and 0xff == 1) { "Sector $sector is not a Mode 1 sector." }
                    16
                }
                else -> {
                    require(raw[15].toInt() and 0xff == 2) { "Sector $sector is not a Mode 2 sector." }
                    require(raw[16] == raw[20] && raw[17] == raw[21] && raw[18] == raw[22] && raw[19] == raw[23]) { "Invalid Mode 2 subheader at sector $sector." }
                    require(raw[18].toInt() and 0x20 == 0) { "Mode 2 Form 2 sector at $sector cannot be represented in an ISO." }
                    24
                }
            }
            System.arraycopy(raw, offset, cooked, 0, 2048)
            output.write(cooked)
            sector++
            if (sector % 2048L == 0L) progress(sector, totalSectors)
        }
        require(sector > 0) { "No data sectors were written." }
        progress(sector, if (totalSectors > 0) totalSectors else sector)
        output.flush()
    }
}
