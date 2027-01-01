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
        const string family = "Logitech G633/G635/G733/G933/G935";
        string[] products = { "0a5c", "0a89", "0a5b", "0a87", "0ab5", "0afe", "0b1f" };
        string[] names = { "G633", "G635", "G933", "G935", "G733", "G733", "G733" };
        string familyExample = "";
        foreach (string product in products)
            familyExample += " " + family + " (USB headset) [0x046D:0x" + product.ToUpperInvariant()
                          + "]\r\n\tCapabilities:\r\n\t* battery\r\n\r\n";
        var matches = Detector.Parse(familyExample + familyExample.ToLowerInvariant());
        Check(matches.Count == products.Length, "Deduplicate by normalized VID/PID, not by family name");
        for (int i = 0; i < products.Length; i++)
            Check(matches[i].Id == "046d:" + products[i] && matches[i].Name == "Logitech " + names[i],
                  "Exact receiver label " + products[i]);
        Check(Detector.Parse(" Other vendor [0x1234:0x0a87]\n\t* battery\n")[0].Name == "Other vendor",
              "Identical PID from another vendor");
        var g935 = Detector.ForEndpoint("Sluchátka (2- Logitech g935 Gaming Headset)");
        Check(g935 != null && g935.Id == Detector.G935 && g935.Name == "Logitech G935", "G935 endpoint");
        foreach(string name in new[]{"Reproduktory (3 - Logitech G935/G933s Gaming Headset)", "G933s/G935",
            "Logitech G933s", "g935 / g933S", "G935/933s", "G933s / 935", "G935/G933s (G935/G933s Gaming Headset)"})
        {
            var match=Detector.ForEndpoint(name);
            Check(match!=null&&match.Id==Detector.G935&&Detector.IsG935Alias(name),"G935 driver alias "+name);
        }
        foreach(string name in new[]{"G935/G933", "G933/G935", "G935/G933s / G522", "G935/G933sX", "G935/G933s and G733",
                                     "G935/G933s / G933", "G933s/G9350", "G935/G93…"})
            Check(Detector.ForEndpoint(name)==null,"Do not guess "+name);
        var g522 = Detector.ForEndpoint("G522 (Logitech g522 LIGHTSPEED)");
        Check(g522 != null && g522.Id == Detector.G522 && g522.Name == "Logitech G522 LIGHTSPEED", "Repeated G522");
        var g933 = Detector.ForEndpoint("Headphones - G933");
        Check(g933 != null && g933.Id == "046d:0a5b" && g933.Name == "Logitech G933", "G933 endpoint");
        foreach (string ambiguous in new[] { null, "", "Headphones", family, "G935 / G933", "g935 + G522",
                      "G935 + G733", "G935/933", "933/G935", "G9350", "G935x", "myG935",
                      "AG522", "G933_1", "G733", "G635" })
            Check(Detector.ForEndpoint(ambiguous) == null, "Manual selection required: " + ambiguous);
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
        var batch = Detector.ReadBatch(new[] { Detector.G522, Detector.G935, "046D:0A87", "" },
            id => id == Detector.G522 ? "false" : "true");
        Check(batch.Count == 2, "One probe per distinct nonempty receiver");
        Check(batch[Detector.G522] == "false" && batch[Detector.G935] == "true", "No cross-talk between receivers");
        Check(Detector.Valid(), "Bundled executable checksum");
        Console.WriteLine("Passed {0} detector tests", checks);
    }
}
