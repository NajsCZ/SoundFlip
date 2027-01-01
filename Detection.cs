// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// Use the VID/PID for selection. A product can expose multiple HID interfaces.
public sealed class Receiver
{
    public string Id, Name;
    public Receiver() {}
    public Receiver(string id, string name) { Id = id; Name = name; }
    public override string ToString() { return Name ?? Id ?? ""; }
}

public static class Detector
{
    public const string G522 = "046d:0b18", G935 = "046d:0a87";
    const string G933 = "046d:0a5b";

    // HeadsetControl 4.4.0 reports one shared family name for several
    // Logitech models. Only the exact USB vendor AND product ID identify them.
    static string ProductName(string id, string fallback)
    {
        switch (id)
        {
            case G522: return "Logitech G522 LIGHTSPEED";
            case G935: return "Logitech G935";
            case G933: return "Logitech G933";
            case "046d:0a5c": return "Logitech G633";
            case "046d:0a89": return "Logitech G635";
            case "046d:0ab5":
            case "046d:0afe":
            case "046d:0b1f": return "Logitech G733";
            default: return fallback;
        }
    }

    static readonly Regex ModelToken = new Regex(@"\b[Gg][0-9]+\w*\b");
    static readonly Regex SharedNumbers = new Regex(@"\b[Gg]?[0-9]{3,}\s*/\s*[Gg]?[0-9]{3,}\b");
    // Both names refer to 046d:0a87. G933 without the S is a different product.
    static readonly Regex G935Pair = new Regex(@"\b(?:G935\s*/\s*G?933S|G933S\s*/\s*G?935)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex G933sName = new Regex(@"\bG933S\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static bool IsG935Alias(string name)
    {
        return !String.IsNullOrEmpty(name) && (G935Pair.IsMatch(name) || G933sName.IsMatch(name));
    }

    // Windows can repeat the same model in the endpoint and adapter names.
    // Multiple different models, family names and variants need manual selection.
    public static Receiver ForEndpoint(string label)
    {
        if (String.IsNullOrWhiteSpace(label)) return null;
        label = G935Pair.Replace(label, "G935");
        if (SharedNumbers.IsMatch(label)) return null;
        string id = null;
        foreach (Match token in ModelToken.Matches(label))
        {
            string match;
            switch (token.Value.ToUpperInvariant())
            {
                case "G522": match = G522; break;
                case "G933S": case "G935": match = G935; break;
                case "G933": match = G933; break;
                default: return null;
            }
            if (id != null && id != match) return null;
            id = match;
        }
        return id == null ? null : new Receiver(id, ProductName(id, label));
    }

    const string ExpectedSha256 = "7655c4f43206a7e53891e86134d5f5b54009c00ec98fd6d6d7095ed218399c96";
    static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Helper = Path.Combine(Folder, "HeadsetControl.exe");
    static readonly Regex UsbId = new Regex(@"\A(?!0000:)[a-fA-F0-9]{4}:(?!0000)[a-fA-F0-9]{4}\z");
    static readonly Regex Header = new Regex(@"^(.+?)\s+\[0[xX]([A-Fa-f0-9]{4}):0[xX]([A-Fa-f0-9]{4})\]$");
    static readonly object Access = new object();

    static bool Check(Stream file)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "")
                .Equals(ExpectedSha256, StringComparison.OrdinalIgnoreCase);
    }

    public static bool Valid()
    {
        try { using (var file = File.OpenRead(Helper)) return Check(file); }
        catch (Exception) { return false; }
    }

    // Only read-only requests. Keep the executable open without write or delete
    // sharing from verification through launch. Each probe targets one USB ID.
    static string Run(string arguments, out int exitCode)
    {
        exitCode = -1;
        try
        {
            using (var file = File.OpenRead(Helper))
            {
                if (!Check(file)) return "Check the bundled HeadsetControl.exe file.";
                var start = new ProcessStartInfo(Helper, arguments) {
                    WorkingDirectory = Folder,
                    CreateNoWindow = true, UseShellExecute = false,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                using (var p = Process.Start(start))
                {
                    var stdout = p.StandardOutput.ReadToEndAsync();
                    var stderr = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(8500))
                    {
                        if (!p.HasExited) p.Kill();
                        return "Receiver check timed out.";
                    }
                    if (!stdout.Wait(500) || !stderr.Wait(500)) return "Receiver check incomplete.";
                    string text = stdout.Result.Trim();
                    exitCode = p.ExitCode;
                    return text;
                }
            }
        }
        catch (Exception) { return "Could not run HeadsetControl.exe."; }
    }

    // For 4.4.0, --capabilities in standard output uses HID enumeration,
    // without querying every readable feature like the extended formats do.
    // --connected alone always reports true for a model lacking battery support.
    internal static List<Receiver> Parse(string output)
    {
        var result = new List<Receiver>();
        var ids = new HashSet<string>();
        Receiver current = null;
        using (var lines = new StringReader(output ?? ""))
        {
            string row;
            while ((row = lines.ReadLine()) != null)
            {
                string line = row.Trim();
                if (line.Length == 0) { current = null; continue; }
                var header = Header.Match(line);
                if (header.Success)
                {
                    string id = (header.Groups[2].Value + ":" + header.Groups[3].Value).ToLowerInvariant();
                    string label = header.Groups[1].Value.Trim();
                    // The CLI optionally appends the USB product name in parentheses.
                    if (label.EndsWith(")", StringComparison.Ordinal))
                    {
                        int start = label.LastIndexOf(" (", StringComparison.Ordinal);
                        if (start > 0 && label.Substring(0, start).Trim().Equals(
                                label.Substring(start + 2, label.Length - start - 3),
                                StringComparison.OrdinalIgnoreCase))
                            label = label.Substring(0, start).Trim();
                    }
                    current = UsbId.IsMatch(id) ? new Receiver(id, ProductName(id, label)) : null;
                }
                else if (current != null && line == "* battery" && ids.Add(current.Id))
                    result.Add(current);
            }
        }
        return result;
    }

    public static List<Receiver> Discover()
    {
        int code;
        string output;
        lock (Access) output = Run("--capabilities", out code);
        return code == 0 ? Parse(output) : new List<Receiver>();
    }

    internal static string Interpret(int code, string output)
    {
        if (code == 0 && (output == "true" || output == "false")) return output;
        if (code == 1 && output == "No supported device found") return "Waiting for receiver";
        if (code == -1 && !String.IsNullOrEmpty(output) && output != "false" && output != "true")
            return output;
        return "Receiver check unavailable.";
    }

    // A sleeping receiver can take almost a second to respond. Poll distinct
    // models together, with a bound on subprocesses. Scans never overlap a batch.
    public static Dictionary<string,string> ProbeAll(IEnumerable<string> sensors)
    {
        return ReadBatch(sensors, Probe);
    }

    internal static Dictionary<string,string> ReadBatch(IEnumerable<string> sensors, Func<string,string> read)
    {
        var ids = new HashSet<string>(sensors, StringComparer.OrdinalIgnoreCase);
        var results = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        lock (Access)
        {
            var options = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 };
            System.Threading.Tasks.Parallel.ForEach(ids, options, id => {
                if (String.IsNullOrEmpty(id)) return;
                string result = read(id);
                lock (results) results.Add(id, result);
            });
        }
        return results;
    }

    // Caller should only select IDs from Discover() or the saved selection.
    // No receiver or process failure must not be interpreted as a power-off.
    public static string Probe(string id)
    {
        if (String.IsNullOrEmpty(id) || !UsbId.IsMatch(id)) return "Select a receiver.";
        int code;
        string output = Run("-d " + id.ToLowerInvariant() + " --timeout 900 --connected", out code);
        return Interpret(code, output);
    }
}
