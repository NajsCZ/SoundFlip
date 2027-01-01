// SPDX-License-Identifier: MIT
using System;
static class DetectionTests
{
    static int checks;
    static void Check(bool success, string name)
    {
        if (!success) throw new Exception(name);
        ++checks;
    }
    static void Main()
    {
        string example =
          "Found 3 supported device(s):\r\n" +
          " Logitech G522 LIGHTSPEED (Logitech G522 LIGHTSPEED) [0x046D:0x0B18]\r\n" +
          "\tCapabilities:\r\n\t* sidetone\r\n\t* battery\r\n\t* lights\r\n\r\n" +
          " No battery [0x1234:0x1111]\r\n\tCapabilities:\r\n\t* sidetone\r\n\r\n" +
          " Another model [0x2222:0x3333]\n\tCapabilities:\n\t* battery\n\n";
        var devices = Detector.Parse(example + example);
        Check(devices.Count == 2, "Battery filtering, multiple devices, duplicate suppression");
        Check(devices[0].Id == "046d:0b18" && devices[0].ToString() == "Logitech G522 LIGHTSPEED", "G522");
        Check(devices[1].Id == "2222:3333" && devices[1].Name == "Another model", "Second receiver");
        Check(Detector.Parse("No supported device found").Count == 0, "Empty");
        Check(Detector.Parse(" Dummy [0x0000:0x1234]\n\t* battery\n").Count == 0, "No wildcard");
        Check(Detector.Interpret(0, "false") == "false", "Confirmed negative");
        Check(Detector.Interpret(0, "true") == "true", "Confirmed positive");
        Check(Detector.Interpret(1, "No supported device found") == "Waiting for receiver", "Unplugged");
        Check(Detector.Interpret(1, "false") != "false", "Failed exit");
        Check(Detector.Interpret(-1, "false") != "false", "Unexpected process status");
        Check(Detector.Interpret(0, "Extra\nfalse") != "false", "Reject malformed read");
        foreach (var id in new [] {null, "", "046d:0b18 -s 30", "0000:0b18", "046d:0000", "046d:0b18\n"})
            Check(Detector.Probe(id) == "Select a receiver.", "Invalid input");
        Check(Detector.Valid(), "Bundled executable checksum");
        Console.WriteLine("Passed {0} detector tests", checks);
    }
}
