using CHDSharp;
using CHDSharp.Models;

namespace CHDStudioMobile;

internal static class ChdIsoConverter
{
    public static void Convert(string chdPath, Stream output)
    {
        var openError = ChdFile.Open(chdPath, out var chd);
        if (openError != ChdError.Chderrnone || chd is null)
            throw new InvalidDataException($"CHD could not be opened ({openError}).");

        using (chd)
        {
            var tracks = chd.Tracks ?? throw new InvalidDataException("This CHD does not contain CD track metadata.");
            if (tracks.Count == 0) throw new InvalidDataException("The CHD contains no tracks.");
            var track = tracks[0];
            var type = track.GetTypeString().ToUpperInvariant();
            var offset = type switch
            {
                "MODE1/2048" => 0,
                "MODE1/2352" => 16,
                "MODE2/2352" => 24,
                _ => throw new NotSupportedException($"The first track type {type} is not supported for ISO output.")
            };
            if (track.TrackType == ChdTrackType.Audio)
                throw new NotSupportedException("The first track is audio; an ISO data track cannot be created from it.");
            var raw = new byte[2352];
            var cooked = new byte[2048];
            for (uint lba = 0; lba < (uint)track.Frames; lba++)
            {
                var error = chd.ReadSector(lba, raw);
                if (error != ChdError.Chderrnone)
                    throw new InvalidDataException($"Could not read sector {lba} ({error}).");
                if (type == "MODE1/2352" && raw[15] != 1)
                    throw new InvalidDataException($"Sector {lba} is not Mode 1.");
                if (type == "MODE2/2352")
                {
                    if (raw[15] != 2) throw new InvalidDataException($"Sector {lba} is not Mode 2.");
                    if (raw[16] != raw[20] || raw[17] != raw[21] || raw[18] != raw[22] || raw[19] != raw[23])
                        throw new InvalidDataException($"Invalid Mode 2 subheader at sector {lba}.");
                    if ((raw[18] & 0x20) != 0)
                        throw new InvalidDataException($"Mode 2 Form 2 sector {lba} cannot be stored in a plain ISO.");
                }
                Buffer.BlockCopy(raw, offset, cooked, 0, cooked.Length);
                output.Write(cooked, 0, cooked.Length);
            }
            output.Flush();
        }
    }
}
