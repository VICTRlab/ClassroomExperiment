using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UXF;

namespace ClassroomVR
{
    /// UXF data handler for the browser. UXF's own file saver needs threads, which web pages do not have,
    /// so files are kept in memory and offered as one zip download. Nothing is sent anywhere.
    public class BrowserZipSaver : DataHandler
    {
        readonly List<(string name, byte[] data)> files = new List<(string, byte[])>();
        string folder = "data";
        public int FileCount => files.Count;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void ClassroomDownload(string name, byte[] data, int size);
#endif
        public override bool CheckIfRiskOfOverwrite(string experiment, string ppid, int sessionNum, string rootPath = "") => false;
        public override void SetUp() { files.Clear(); folder = $"{session.experimentName}_{session.ppid}_{DateTime.Now:yyyyMMdd-HHmmss}"; }
        public override string HandleDataTable(UXFDataTable table, string experiment, string ppid, int n, string dataName, UXFDataType type, int trial = 0) => Add(string.Join("\n", table.GetCSVLines()), dataName, ".csv", type, trial);
        public override string HandleJSONSerializableObject(List<object> o, string experiment, string ppid, int n, string dataName, UXFDataType type, int trial = 0) => Add(MiniJSON.Json.Serialize(o), dataName, ".json", type, trial);
        public override string HandleJSONSerializableObject(Dictionary<string, object> o, string experiment, string ppid, int n, string dataName, UXFDataType type, int trial = 0) => Add(MiniJSON.Json.Serialize(o), dataName, ".json", type, trial);
        public override string HandleText(string text, string experiment, string ppid, int n, string dataName, UXFDataType type, int trial = 0) => Add(text, dataName, ".txt", type, trial);
        public override string HandleBytes(byte[] bytes, string experiment, string ppid, int n, string dataName, UXFDataType type, int trial = 0) => Add(bytes, dataName, ".bin", type, trial);

        string Add(string text, string name, string ext, UXFDataType type, int trial) => Add(Encoding.UTF8.GetBytes(text), name, ext, type, trial);
        string Add(byte[] data, string name, string ext, UXFDataType type, int trial)
        {
            if (type.GetDataLevel() == UXFDataLevel.PerTrial) name += $"_T{trial:000}";
            string dir = type.GetFolderName(), path = (dir.Length > 0 ? dir + "/" : "") + name + ext;
            files.Add((path, data)); return path;
        }

        public void Download()
        {
            byte[] zip = BuildZip(files);
#if UNITY_WEBGL && !UNITY_EDITOR
            ClassroomDownload(folder + ".zip", zip, zip.Length);
#else
            File.WriteAllBytes(Path.Combine(Application.persistentDataPath, folder + ".zip"), zip);
#endif
        }

        /// Plain (uncompressed) zip, which every operating system opens.
        public static byte[] BuildZip(List<(string name, byte[] data)> entries)
        {
            var ms = new MemoryStream(); var w = new BinaryWriter(ms); var central = new MemoryStream(); var c = new BinaryWriter(central);
            foreach (var (name, data) in entries)
            {
                byte[] n = Encoding.UTF8.GetBytes(name); uint crc = Crc(data), at = (uint)ms.Position;
                void Common(BinaryWriter b) { b.Write((ushort)20); b.Write((ushort)0x800); b.Write((ushort)0); b.Write((ushort)0); b.Write((ushort)0x21); b.Write(crc); b.Write(data.Length); b.Write(data.Length); b.Write((ushort)n.Length); b.Write((ushort)0); }
                w.Write(0x04034b50); Common(w); w.Write(n); w.Write(data);
                c.Write(0x02014b50); c.Write((ushort)20); Common(c); c.Write((ushort)0); c.Write((ushort)0); c.Write((ushort)0); c.Write(0); c.Write(at); c.Write(n);
            }
            uint start = (uint)ms.Position; w.Write(central.ToArray());
            w.Write(0x06054b50); w.Write(0); w.Write((ushort)entries.Count); w.Write((ushort)entries.Count); w.Write((uint)central.Length); w.Write(start); w.Write((ushort)0);
            return ms.ToArray();
        }

        static uint Crc(byte[] d) { uint r = 0xFFFFFFFF; foreach (byte b in d) { r ^= b; for (int k = 0; k < 8; k++) r = (r & 1) != 0 ? (r >> 1) ^ 0xEDB88320 : r >> 1; } return ~r; }
    }
}
