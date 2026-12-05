namespace Moodwave.Scoring;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

/// <summary>
/// Minimal RFC 4180 CSV reader for the lexicon files: header row, comma separator, double-quoted
/// fields with "" escapes, LF or CRLF line endings, optional UTF-8 BOM. Rows are returned as
/// dictionaries keyed by header name.
/// </summary>
public static class CsvTable
{
    public static IReadOnlyList<IReadOnlyDictionary<string, string>> ReadFile(string path) =>
        Parse(File.ReadAllText(path, Encoding.UTF8));

    public static IReadOnlyList<IReadOnlyDictionary<string, string>> Parse(string text)
    {
        if (text.Length > 0 && text[0] == '﻿')
            text = text[1..];

        var records = ParseRecords(text);
        var result = new List<IReadOnlyDictionary<string, string>>();
        if (records.Count == 0)
            return result;

        var header = records[0];
        for (int r = 1; r < records.Count; r++)
        {
            var fields = records[r];
            if (fields.Count == 1 && fields[0].Length == 0)
                continue; // blank line

            var row = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int c = 0; c < header.Count; c++)
                row[header[c]] = c < fields.Count ? fields[c] : string.Empty;
            result.Add(row);
        }
        return result;
    }

    private static List<List<string>> ParseRecords(string text)
    {
        var records = new List<List<string>>();
        var fields = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;
        bool fieldStarted = false;

        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(ch);
                }
                continue;
            }

            switch (ch)
            {
                case '"' when !fieldStarted || field.Length == 0:
                    inQuotes = true;
                    fieldStarted = true;
                    break;
                case ',':
                    fields.Add(field.ToString());
                    field.Clear();
                    fieldStarted = false;
                    break;
                case '\r':
                    break; // handled by the following \n (or ignored at end of file)
                case '\n':
                    fields.Add(field.ToString());
                    records.Add(fields);
                    fields = new List<string>();
                    field.Clear();
                    fieldStarted = false;
                    break;
                default:
                    field.Append(ch);
                    fieldStarted = true;
                    break;
            }
        }

        if (field.Length > 0 || fields.Count > 0 || fieldStarted)
        {
            fields.Add(field.ToString());
            records.Add(fields);
        }
        return records;
    }
}
