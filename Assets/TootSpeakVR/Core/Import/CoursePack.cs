using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TootSpeak.Core.Json;

namespace TootSpeak.Core.Import
{
    public sealed class CoursePackManifest
    {
        public string Format = string.Empty;
        public int Version;
        public string CollectionId = string.Empty;
        public string CollectionName = string.Empty;
        public List<string> Lessons = new List<string>();
    }

    public sealed class CoursePackEntry
    {
        public string LessonId = string.Empty;
        public byte[] LessonJson = Array.Empty<byte>();
        public byte[] AudioBytes = Array.Empty<byte>();
        public string AudioFilename = string.Empty;
    }

    public sealed class CoursePackContents
    {
        public CoursePackManifest Manifest = new CoursePackManifest();
        public List<CoursePackEntry> Entries = new List<CoursePackEntry>();
    }

    public sealed class CoursePackException : Exception
    {
        public CoursePackException(string message) : base(message) { }
    }

    /// <summary>
    /// Reader for Toot Speak's .tootpack format (uncompressed ustar archive):
    ///   manifest.json
    ///   lessons/&lt;lessonID&gt;/lesson.json
    ///   lessons/&lt;lessonID&gt;/audio.&lt;ext&gt;
    /// </summary>
    public static class CoursePack
    {
        public const string FormatName = "tootspeak-coursepack";
        public const int CurrentVersion = 1;
        private static readonly HashSet<string> AudioExtensions = new HashSet<string>(StringComparer.Ordinal)
        {
            "mp3", "wav", "m4a", "aac", "ogg", "flac"
        };

        public static bool IsSafeComponent(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 128 || s == "." || s == "..") return false;
            foreach (char c in s)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.';
                if (!ok) return false;
            }
            return true;
        }

        public static bool IsAudioName(string s)
        {
            var parts = s.Split('.');
            return parts.Length == 2 && parts[0] == "audio" && AudioExtensions.Contains(parts[1].ToLowerInvariant());
        }

        public static bool IsAllowedPath(string path)
        {
            if (path == "manifest.json") return true;
            var parts = path.Split('/');
            return parts.Length == 3 && parts[0] == "lessons" && IsSafeComponent(parts[1])
                   && (parts[2] == "lesson.json" || IsAudioName(parts[2]));
        }

        public static CoursePackContents Read(string packPath, string extractDirectory)
        {
            using var fs = File.OpenRead(packPath);
            var entries = Read(fs, extractDirectory);
            return entries;
        }

        public static CoursePackContents Read(Stream stream, string extractDirectory)
        {
            Directory.CreateDirectory(extractDirectory);
            var files = TarReader.ReadAll(stream, IsAllowedPath);
            if (!files.TryGetValue("manifest.json", out byte[] manifestBytes))
                throw new CoursePackException("这不是 Toot Speak 课程包（缺少 manifest.json）。");

            CoursePackManifest manifest;
            try
            {
                var root = SimpleJson.ParseObject(Encoding.UTF8.GetString(manifestBytes));
                manifest = new CoursePackManifest
                {
                    Format = root.TryGetValue("format", out var f) ? f as string ?? string.Empty : string.Empty,
                    Version = root.TryGetValue("version", out var v) ? Convert.ToInt32(v) : 0,
                };
                if (root.TryGetValue("collection", out var c) && c is Dictionary<string, object> col)
                {
                    manifest.CollectionId = col.TryGetValue("id", out var ci) ? ci as string ?? string.Empty : string.Empty;
                    manifest.CollectionName = col.TryGetValue("name", out var cn) ? cn as string ?? string.Empty : string.Empty;
                }
                if (root.TryGetValue("lessons", out var ls) && ls is List<object> list)
                    manifest.Lessons = list.Select(x => x as string).Where(x => !string.IsNullOrEmpty(x)).ToList();
            }
            catch (Exception ex)
            {
                throw new CoursePackException($"课程包清单损坏：{ex.Message}");
            }

            if (manifest.Format != FormatName)
                throw new CoursePackException("这不是 Toot Speak 课程包。");
            if (manifest.Version > CurrentVersion)
                throw new CoursePackException($"课程包版本 {manifest.Version} 比当前应用新，请先更新应用。");

            var result = new CoursePackContents { Manifest = manifest };
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in manifest.Lessons)
            {
                if (!IsSafeComponent(id) || !seen.Add(id)) continue;
                string jsonPath = $"lessons/{id}/lesson.json";
                if (!files.TryGetValue(jsonPath, out byte[] lessonJson))
                    throw new CoursePackException($"缺少课程 {id} 的数据文件。");

                string jsonText = Encoding.UTF8.GetString(lessonJson);
                var lessonObj = SimpleJson.ParseObject(jsonText);
                string audioFilename = lessonObj.TryGetValue("audioFilename", out var af) ? af as string ?? string.Empty : string.Empty;
                string audioPath = $"lessons/{id}/{audioFilename}";
                if (lessonObj.TryGetValue("id", out var lid) && lid as string != id)
                    throw new CoursePackException($"课程 {id} 的 ID 不一致。");
                if (!IsAudioName(audioFilename) || !files.TryGetValue(audioPath, out byte[] audioBytes))
                    throw new CoursePackException($"课程 {id} 缺少音频。");

                result.Entries.Add(new CoursePackEntry
                {
                    LessonId = id,
                    LessonJson = lessonJson,
                    AudioBytes = audioBytes,
                    AudioFilename = audioFilename
                });
            }
            if (result.Entries.Count == 0)
                throw new CoursePackException("课程包里没有课程。");
            return result;
        }

        public static void Write(string packPath, CoursePackManifest manifest, IEnumerable<CoursePackEntry> entries)
        {
            using var fs = File.Create(packPath);
            var writer = new TarWriter(fs);
            var manifestObj = new Dictionary<string, object>
            {
                ["format"] = FormatName,
                ["version"] = CurrentVersion,
                ["collection"] = new Dictionary<string, object> { ["id"] = manifest.CollectionId, ["name"] = manifest.CollectionName },
                ["lessons"] = manifest.Lessons.Cast<object>().ToList()
            };
            writer.Add("manifest.json", Encoding.UTF8.GetBytes(SimpleJson.Stringify(manifestObj)));
            foreach (var entry in entries)
            {
                if (!IsSafeComponent(entry.LessonId) || !IsAudioName(entry.AudioFilename))
                    throw new CoursePackException($"课程 {entry.LessonId} 的文件名不合规。");
                writer.Add($"lessons/{entry.LessonId}/lesson.json", entry.LessonJson);
                writer.Add($"lessons/{entry.LessonId}/{entry.AudioFilename}", entry.AudioBytes);
            }
            writer.Finish();
        }
    }

    public static class TarReader
    {
        public static Dictionary<string, byte[]> ReadAll(Stream stream, Func<string, bool> accept)
        {
            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            var header = new byte[512];
            while (true)
            {
                if (!ReadExact(stream, header, 512)) break;
                if (header.All(b => b == 0)) break;
                string name = ReadString(header, 0, 100);
                string prefix = ReadString(header, 345, 155);
                string path = string.IsNullOrEmpty(prefix) ? name : $"{prefix}/{name}";
                string typeFlag = ReadString(header, 156, 1);
                long size = ReadOctal(header, 124, 12);

                if (typeFlag == "x" || typeFlag == "g") // pax extended header
                {
                    byte[] pax = ReadPadded(stream, size);
                    string paxPath = ParsePaxPath(pax);
                    if (!string.IsNullOrEmpty(paxPath)) path = paxPath;
                    continue;
                }
                if (typeFlag == "0" || typeFlag == "\0" || typeFlag == string.Empty)
                {
                    byte[] data = ReadPadded(stream, size);
                    if (accept(path) && !files.ContainsKey(path)) files[path] = data;
                }
                else
                {
                    SkipPadded(stream, size);
                }
            }
            return files;
        }

        private static string ParsePaxPath(byte[] pax)
        {
            int i = 0;
            while (i < pax.Length)
            {
                int space = Array.IndexOf(pax, (byte)' ', i);
                if (space < 0) break;
                string lenStr = Encoding.ASCII.GetString(pax, i, space - i);
                if (!int.TryParse(lenStr, out int len) || len <= 0 || i + len > pax.Length) break;
                string record = Encoding.UTF8.GetString(pax, space + 1, len - (space - i) - 2);
                int eq = record.IndexOf('=');
                if (eq > 0 && record.Substring(0, eq) == "path") return record.Substring(eq + 1);
                i += len;
            }
            return null;
        }

        private static string ReadString(byte[] buf, int offset, int length)
        {
            int end = offset;
            while (end < offset + length && buf[end] != 0) end++;
            return Encoding.UTF8.GetString(buf, offset, end - offset);
        }

        private static long ReadOctal(byte[] buf, int offset, int length)
        {
            string s = ReadString(buf, offset, length).Trim();
            if (s.Length == 0) return 0;
            try { return Convert.ToInt64(s, 8); } catch { return 0; }
        }

        private static bool ReadExact(Stream stream, byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = stream.Read(buffer, read, count - read);
                if (n <= 0) return false;
                read += n;
            }
            return true;
        }

        private static byte[] ReadPadded(Stream stream, long size)
        {
            var data = new byte[size];
            if (size > 0 && !ReadExact(stream, data, (int)size))
                throw new CoursePackException("课程包文件不完整。");
            long pad = (512 - (size % 512)) % 512;
            if (pad > 0)
            {
                var skip = new byte[pad];
                ReadExact(stream, skip, (int)pad);
            }
            return data;
        }

        private static void SkipPadded(Stream stream, long size)
        {
            long total = size + ((512 - (size % 512)) % 512);
            var buffer = new byte[4096];
            while (total > 0)
            {
                int chunk = (int)Math.Min(buffer.Length, total);
                if (!ReadExact(stream, buffer, chunk)) break;
                total -= chunk;
            }
        }
    }

    public sealed class TarWriter
    {
        private readonly Stream _stream;

        public TarWriter(Stream stream) { _stream = stream; }

        public void Add(string path, byte[] data)
        {
            byte[] header = CreateHeader(path, data.Length);
            _stream.Write(header, 0, header.Length);
            _stream.Write(data, 0, data.Length);
            long pad = (512 - (data.Length % 512)) % 512;
            if (pad > 0) _stream.Write(new byte[pad], 0, (int)pad);
        }

        public void Finish()
        {
            _stream.Write(new byte[1024], 0, 1024);
        }

        private static byte[] CreateHeader(string path, long size)
        {
            var header = new byte[512];
            var bytes = Encoding.UTF8.GetBytes(path);
            string name = path, prefix = string.Empty;
            if (bytes.Length > 100)
            {
                int cut = path.LastIndexOf('/');
                if (cut <= 0 || Encoding.UTF8.GetByteCount(path.Substring(0, cut)) > 155 || bytes.Length - cut - 1 > 100)
                    throw new CoursePackException($"路径过长：{path}");
                prefix = path.Substring(0, cut);
                name = path.Substring(cut + 1);
            }
            WriteAscii(header, 0, 100, name);
            WriteOctal(header, 100, 8, 420); // 0644
            WriteOctal(header, 108, 8, 0);
            WriteOctal(header, 116, 8, 0);
            WriteOctal(header, 124, 12, size);
            WriteOctal(header, 136, 12, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            for (int i = 148; i < 156; i++) header[i] = 0x20;
            header[156] = (byte)'0';
            WriteAscii(header, 257, 6, "ustar\0");
            WriteAscii(header, 263, 2, "00");
            WriteAscii(header, 345, 155, prefix);

            uint sum = 0;
            foreach (byte b in header) sum += b;
            string chk = Convert.ToString(sum, 8).PadLeft(6, '0') + "\0 ";
            WriteAscii(header, 148, 8, chk);
            return header;
        }

        private static void WriteAscii(byte[] buf, int offset, int length, string value)
        {
            var bytes = Encoding.UTF8.GetBytes(value);
            Array.Copy(bytes, 0, buf, offset, Math.Min(bytes.Length, length));
        }

        private static void WriteOctal(byte[] buf, int offset, int length, long value)
        {
            string s = Convert.ToString(value, 8).PadLeft(length - 1, '0') + "\0";
            WriteAscii(buf, offset, length, s);
        }
    }
}
