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
    // sharing from verification through launch. Avoid overlapping USB requests.
    static string Run(string arguments, out int exitCode)
    {
        exitCode = -1;
        lock (Access)
        {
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
                    current = UsbId.IsMatch(id) ? new Receiver(id, label) : null;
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
        var output = Run("--capabilities", out code);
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
