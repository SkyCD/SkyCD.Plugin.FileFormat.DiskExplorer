using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CsvHelper;
using SkyCD.Text.Encodings;
using SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Models;
using SkyCD.Plugin.FileFormat.DiskExplorer.Models;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Delimited.Parsing;

/// <summary>
/// Content-aware recognizer for the Disk Explorer delimited-text profile.
/// Requires a header row with at least two recognized column labels and
/// uniform column counts on sampled rows. VVV-shaped exports (PhysicalPath,
/// Last modified, Ext headers) and XML/HTML reports are never claimed.
/// The scan is bounded.
/// </summary>
public static class DiskExplorerDelimitedRecognizer
{
    private static readonly char[] CandidateSeparators = [',', '\t', ';', '|'];

    private static readonly string[] VetoHeaders = ["PhysicalPath", "Last modified", "Ext"];

    private const int MaxProbeLines = 50;
    private const int MaxProbeChars = 32768;
    private const int MinKnownHeaders = 2;
    private const int MaxProbeRecordBytes = MaxProbeChars * 4;

    /// <summary>
    /// Inspects the stream content and returns true when it looks like a Disk
    /// Explorer delimited-text report. The stream position is preserved.
    /// </summary>
    public static bool IsDiskExplorerDelimited(Stream stream)
    {
        if (!stream.CanRead || !stream.CanSeek)
        {
            return false;
        }

        var initialPosition = stream.Position;
        try
        {
            var position = stream.Position;
            var preamble = new byte[3];
            var read = stream.Read(preamble, 0, preamble.Length);
            if (read == 3 && preamble[0] == 0xEF && preamble[1] == 0xBB && preamble[2] == 0xBF)
            {
                position += 3;
            }

            foreach (var separator in CandidateSeparators)
            {
                stream.Position = position;
                if (MatchesSeparator(stream, separator))
                {
                    return true;
                }
            }

            return false;
        }
        catch
        {
            return false;
        }
        finally
        {
            stream.Position = initialPosition;
        }
    }

    private static bool MatchesSeparator(Stream stream, char separator)
    {
        using var reader = new StreamReader(
            stream,
            LegacyEncoding.Windows1252,
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 4096,
            leaveOpen: true);
        var options = new CsvReaderOptions
        {
            Separator = separator,
            HasHeader = false,
            Mode = CsvMode.Rfc4180,
            AllowLineBreaksInQuotes = true,
            SkipEmptyLines = true,
            MalformedData = CsvMalformedDataHandling.Recover,
            MaxRecordSize = MaxProbeRecordBytes
        };
        using var csv = CsvReader.Create(reader, options, leaveOpen: true);

        List<string>? header = null;
        List<string>? probeRow = null;
        var chars = 0;
        var lines = 0;
        while (lines < MaxProbeLines && TryReadRecord(csv, out var record, out var recordChars))
        {
            chars += recordChars;
            if (chars > MaxProbeChars)
            {
                break;
            }

            if (record.Count == 1 && string.IsNullOrWhiteSpace(record[0]))
            {
                continue;
            }

            lines++;
            if (header is null)
            {
                header = record;
                continue;
            }

            probeRow = record;
            break;
        }

        return header is not null && MatchesHeader(header, probeRow);
    }

    private static bool TryReadRecord(CsvReader csv, out List<string> record, out int recordChars)
    {
        record = [];
        recordChars = 0;
        try
        {
            if (!csv.Read())
            {
                return false;
            }

            recordChars = csv.FieldCount;
            for (var i = 0; i < csv.FieldCount; i++)
            {
                var value = csv.GetString(i) ?? string.Empty;
                record.Add(value);
                recordChars += value.Length;
            }

            return true;
        }
        catch (CsvFormatException)
        {
            return false;
        }
    }

    private static bool MatchesHeader(List<string> header, List<string>? probeRow)
    {
        if (header.Count < 2)
        {
            return false;
        }

        // VVV-shaped exports share some labels; their distinctive headers veto the match.
        foreach (var label in header)
        {
            var trimmed = label.Trim().Trim('"');
            foreach (var veto in VetoHeaders)
            {
                if (trimmed.Equals(veto, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
        }

        var knownHits = 0;
        foreach (var label in header)
        {
            var trimmed = label.Trim().Trim('"');
            if (DiskExplorerNames.MapField(trimmed) != DiskExplorerField.Unknown
                || DiskExplorerDelimitedColumns.IsStructural(trimmed))
            {
                knownHits++;
            }
        }

        if (knownHits < MinKnownHeaders)
        {
            return false;
        }

        // Only the header plus the first data row must agree: deeper
        // inconsistencies are reported precisely by the parser instead.
        return probeRow is null || probeRow.Count == header.Count;
    }
}
