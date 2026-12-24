using System.Text.RegularExpressions;

namespace CHDStudioMobile;

internal static class CueBinIsoConverter
{
    private sealed class CueTrack
    {
        public int Number { get; init; }
        public string Type { get; init; } = "";
        public string FileName { get; init; } = "";
        public long? Index00 { get; set; }
        public long? Index01 { get; set; }
    }

    public static int CountMode2Form2Sectors(string cuePath, IReadOnlyDictionary<string, string> binFiles)
    {
        var tracks = Parse(File.ReadAllLines(cuePath));
        var data = tracks.FirstOrDefault(t => t.Type.StartsWith("MODE2/", StringComparison.OrdinalIgnoreCase));
        if (data is null) return 0;

        var key = Path.GetFileName(data.FileName);
        var binPath = binFiles.FirstOrDefault(p => string.Equals(Path.GetFileName(p.Key), key, StringComparison.OrdinalIgnoreCase)).Value;
        if (string.IsNullOrEmpty(binPath))
            throw new FileNotFoundException($"Select the BIN file referenced by the CUE sheet: {key}");

        var start = data.Index01 ?? throw new InvalidDataException($"Track {data.Number} has no INDEX 01.");
        var next = tracks.Where(t => t.FileName.Equals(data.FileName, StringComparison.OrdinalIgnoreCase)
                                  && t.Number > data.Number)
            .Select(t => t.Index00 ?? t.Index01)
            .Where(v => v.HasValue && v.Value > start)
            .Select(v => v!.Value).DefaultIfEmpty(-1).Min();

        const int sectorSize = 2352;
        using var input = new FileStream(binPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024);
        var startByte = checked(start * sectorSize);
        var endByte = next >= 0 ? checked(next * sectorSize) : input.Length;
        if (startByte > input.Length || endByte > input.Length || endByte < startByte)
            throw new InvalidDataException("CUE track boundaries exceed the BIN file size.");
        var remaining = endByte - startByte;
        if (remaining == 0 || remaining % sectorSize != 0)
            throw new InvalidDataException("The selected track has an incomplete sector in its BIN file.");

        input.Position = startByte;
        var raw = new byte[sectorSize];
        var count = 0;
        long sector = 0;
        while (remaining > 0)
        {
            input.ReadExactly(raw);
            if (raw[15] != 2) throw new InvalidDataException($"Sector {sector} is not Mode 2.");
            if (raw[16] != raw[20] || raw[17] != raw[21] || raw[18] != raw[22] || raw[19] != raw[23])
                throw new InvalidDataException($"Invalid Mode 2 subheader at sector {sector}.");
            if ((raw[18] & 0x20) != 0) count++;
            remaining -= sectorSize;
            sector++;
        }
        return count;
    }

    public static int Convert(string cuePath, IReadOnlyDictionary<string, string> binFiles, Stream output)
    {
        var tracks = Parse(File.ReadAllLines(cuePath));
        var data = tracks.FirstOrDefault(t => t.Type.StartsWith("MODE1/", StringComparison.OrdinalIgnoreCase)
                                           || t.Type.StartsWith("MODE2/", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("The CUE sheet contains no supported data track.");

        var key = Path.GetFileName(data.FileName);
        var binPath = binFiles.FirstOrDefault(p => string.Equals(Path.GetFileName(p.Key), key, StringComparison.OrdinalIgnoreCase)).Value;
        if (string.IsNullOrEmpty(binPath))
            throw new FileNotFoundException($"Select the BIN file referenced by the CUE sheet: {key}");

        var start = data.Index01 ?? throw new InvalidDataException($"Track {data.Number} has no INDEX 01.");
        var next = tracks.Where(t => t.FileName.Equals(data.FileName, StringComparison.OrdinalIgnoreCase)
                                  && t.Number > data.Number)
            .Select(t => t.Index00 ?? t.Index01)
            .Where(v => v.HasValue && v.Value > start)
            .Select(v => v!.Value).DefaultIfEmpty(-1).Min();

        var sectorSize = data.Type.ToUpperInvariant() switch
        {
            "MODE1/2048" => 2048,
            "MODE1/2352" => 2352,
            "MODE2/2352" => 2352,
            _ => throw new NotSupportedException($"Unsupported data track format: {data.Type}.")
        };
        var offset = data.Type.ToUpperInvariant() switch
        {
            "MODE1/2048" => 0,
            "MODE1/2352" => 16,
            "MODE2/2352" => 24,
            _ => 0
        };

        using var input = new FileStream(binPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024);
        var startByte = checked(start * sectorSize);
        if (startByte > input.Length) throw new InvalidDataException("The BIN file ends before the data track starts.");
        var endByte = next >= 0 ? checked(next * sectorSize) : input.Length;
        if (endByte > input.Length || endByte < startByte) throw new InvalidDataException("CUE track boundaries exceed the BIN file size.");
        var remaining = endByte - startByte;
        if (remaining == 0 || remaining % sectorSize != 0) throw new InvalidDataException("The selected track has an incomplete sector in its BIN file.");
        input.Position = startByte;
        var raw = new byte[sectorSize];
        var cooked = new byte[2048];
        long sector = 0;
        var form2Sectors = 0;
        while (remaining > 0)
        {
            input.ReadExactly(raw);
            if (data.Type.Equals("MODE1/2352", StringComparison.OrdinalIgnoreCase))
            {
                if (raw[15] != 1) throw new InvalidDataException($"Sector {sector} is not Mode 1.");
            }
            else if (data.Type.Equals("MODE2/2352", StringComparison.OrdinalIgnoreCase))
            {
                if (raw[15] != 2) throw new InvalidDataException($"Sector {sector} is not Mode 2.");
                if (raw[16] != raw[20] || raw[17] != raw[21] || raw[18] != raw[22] || raw[19] != raw[23])
                    throw new InvalidDataException($"Invalid Mode 2 subheader at sector {sector}.");
                // Mode 2 Form 2 carries 2324 user bytes. A plain ISO stores
                // only 2048 bytes per sector, so keep the first 2048 bytes
                // as a best-effort conversion and report the lossy sectors.
                if ((raw[18] & 0x20) != 0) form2Sectors++;
            }
            Buffer.BlockCopy(raw, offset, cooked, 0, 2048);
            output.Write(cooked, 0, cooked.Length);
            remaining -= sectorSize;
            sector++;
        }
        if (sector == 0) throw new InvalidDataException("No data sectors were written.");
        output.Flush();
        return form2Sectors;
    }

    private static List<CueTrack> Parse(IEnumerable<string> lines)
    {
        var tracks = new List<CueTrack>();
        string? currentFile = null;
        CueTrack? currentTrack = null;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            var file = Regex.Match(line, "^FILE\\s+(?:\"([^\"]+)\"|(\\S+))\\s+\\S+", RegexOptions.IgnoreCase);
            if (file.Success) { currentFile = file.Groups[1].Success ? file.Groups[1].Value : file.Groups[2].Value; currentTrack = null; continue; }
            var track = Regex.Match(line, "^TRACK\\s+(\\d+)\\s+(\\S+)", RegexOptions.IgnoreCase);
            if (track.Success)
            {
                if (currentFile is null) throw new InvalidDataException("CUE TRACK appears before FILE.");
                currentTrack = new CueTrack { Number = int.Parse(track.Groups[1].Value), Type = track.Groups[2].Value, FileName = currentFile };
                tracks.Add(currentTrack); continue;
            }
            var index = Regex.Match(line, "^INDEX\\s+(00|01)\\s+(\\d{2}):(\\d{2}):(\\d{2})", RegexOptions.IgnoreCase);
            if (index.Success && currentTrack is not null)
            {
                var frame = (long.Parse(index.Groups[2].Value) * 60 + long.Parse(index.Groups[3].Value)) * 75 + long.Parse(index.Groups[4].Value);
                if (index.Groups[1].Value == "00") currentTrack.Index00 = frame; else currentTrack.Index01 = frame;
            }
        }
        if (tracks.Count == 0) throw new InvalidDataException("The CUE sheet contains no tracks.");
        return tracks;
    }
}
