using System;
using System.Globalization;

namespace SkyCD.Plugin.FileFormat.DiskExplorer.Models;

internal static class DiskExplorerReportNumbers
{
    internal static bool TryParse(DiskExplorerField field, string text, out ulong value)
    {
        text = text.Trim();
        if (ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        if (field == DiskExplorerField.Size)
        {
            var separator = text.LastIndexOf(' ');
            if (separator <= 0)
            {
                return false;
            }

            var scale = text[(separator + 1)..] switch
            {
                "B" => 1m,
                "KB" => 1024m,
                "MB" => 1024m * 1024,
                "GB" => 1024m * 1024 * 1024,
                "TB" => 1024m * 1024 * 1024 * 1024,
                _ => 0m
            };
            if (scale == 0 || !decimal.TryParse(text.AsSpan(0, separator), NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out var displayed) || displayed > ulong.MaxValue / scale)
            {
                return false;
            }

            value = (ulong)decimal.Round(displayed * scale, MidpointRounding.AwayFromZero);
            return true;
        }

        var groups = text.Split(' ');
        if (groups.Length < 2 || groups[0].Length is < 1 or > 3)
        {
            return false;
        }

        foreach (var group in groups.AsSpan(1))
        {
            if (group.Length != 3)
            {
                return false;
            }
        }

        return ulong.TryParse(string.Concat(groups), NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
