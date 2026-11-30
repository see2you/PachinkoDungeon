using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace PD.Data
{
    /// <summary>
    /// 원격 표를 주는 곳 (창구). 서버는 아직 없다: 주소와 받는 방법(유니티의 UnityWebRequest 등)은 이 창구를 채우는 쪽(PD.Game)이 정한다.
    /// 테스트는 가짜 소스로 한다.
    /// </summary>
    public interface ITableSource
    {
        /// <summary>원격의 표 목록(<see cref="TableManifest"/>의 글).</summary>
        Task<string> GetManifestAsync(CancellationToken ct);

        /// <summary>표 하나의 JSON 글. 목록의 지문으로 가리킨다 (받은 글의 지문은 부르는 쪽이 다시 본다).</summary>
        Task<string> GetTableAsync(string name, string fingerprint, CancellationToken ct);
    }

    /// <summary>
    /// 원격 표의 설정 (<c>Assets/_Project/Config/remote_tables.json</c>). 주소가 비어 있으면 원격 표를 쓰지 않는다 (지금: 서버가 없다).
    /// </summary>
    public sealed class RemoteTableConfig
    {
        public string BaseUrl = "";
        public double TimeoutSec = 10;

        public bool Enabled
        {
            get { return !string.IsNullOrEmpty(BaseUrl); }
        }

        public static RemoteTableConfig Parse(string json)
        {
            var o = TableJson.Parse(json) as JObject;
            if (o == null) throw new InvalidDataException("원격 표 설정이 객체가 아니다");
            var c = new RemoteTableConfig();
            JToken u = o["base_url"], t = o["timeout_sec"];
            if (u != null && u.Type == JTokenType.String) c.BaseUrl = (string)u;
            if (t != null && (t.Type == JTokenType.Integer || t.Type == JTokenType.Float) && JsValue.ToNumber(t) > 0) c.TimeoutSec = JsValue.ToNumber(t);
            return c;
        }
    }

    /// <summary>앱에 든 표: 글들과 그 목록. 유니티에서는 PD.Game이 앱 안의 글을 모아 만든다. 에디터와 테스트는 폴더에서.</summary>
    public sealed class TableBundle
    {
        public readonly TableManifest Manifest;
        readonly Dictionary<string, string> _texts;

        public TableBundle(TableManifest manifest, IDictionary<string, string> texts)
        {
            Manifest = manifest;
            _texts = new Dictionary<string, string>(texts, StringComparer.Ordinal);
            foreach (string name in manifest.Tables.Keys)
                if (!_texts.ContainsKey(name)) throw new InvalidDataException("앱의 표 목록에 있는 표가 없다: " + name);
            foreach (string name in _texts.Keys)
                if (!manifest.Tables.ContainsKey(name)) throw new InvalidDataException("앱의 표가 목록에 없다: " + name);
        }

        /// <summary>표 폴더(<c>Assets/_Project/Data</c>)와 목록 파일에서.</summary>
        public static TableBundle FromDirectory(string dataDir, string manifestPath)
        {
            var utf8 = new UTF8Encoding(false, true);
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string f in Directory.GetFiles(dataDir, "*.json", SearchOption.TopDirectoryOnly))
            {
                string fileName = Path.GetFileName(f);
                if (!fileName.EndsWith(".json", StringComparison.Ordinal)) continue;
                texts[fileName.Substring(0, fileName.Length - 5)] = File.ReadAllText(f, utf8);
            }
            return new TableBundle(TableManifest.Parse(File.ReadAllText(manifestPath, utf8)), texts);
        }

        public string Text(string name)
        {
            string s;
            return _texts.TryGetValue(name, out s) ? s : null;
        }

        /// <summary>앱의 표 묶음 그대로.</summary>
        public TableSet Tables()
        {
            return TableSet.FromJson(_texts);
        }
    }

    /// <summary>
    /// 받아 둔 표 (폴더 하나: PD.Game이 <c>Application.persistentDataPath</c> 아래를 준다).
    /// <c>t/이름.지문.json</c>에 표를 두고(지문이 이름에 있어 한 번 쓴 파일은 바뀌지 않는다) <c>manifest.json</c>이 지금 쓰는 묶음을 가리킨다.
    /// 들일 때는 표 파일을 다 쓴 뒤 목록을 바꾼다 (각각 임시 파일에 쓰고 디스크에 내린 뒤 이름을 바꾼다). 그래서 쓰다가 앱이 꺼져도
    /// 목록은 앞의 묶음이나 새 묶음 둘 중 하나를 온전히 가리킨다. 앱의 표와 같은 표는 따로 두지 않는다.
    /// </summary>
    public sealed class TableCache
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        readonly string _dir;

        public TableCache(string directory)
        {
            if (string.IsNullOrEmpty(directory)) throw new ArgumentException("표 폴더가 없다", "directory");
            _dir = directory;
        }

        public string ManifestPath
        {
            get { return Path.Combine(_dir, "manifest.json"); }
        }

        public string TablePath(string name, string fingerprint)
        {
            if (!TableManifest.IsName(name) || !TableManifest.IsFingerprint(fingerprint)) throw new ArgumentException("표 이름이나 지문이 틀렸다");
            return Path.Combine(_dir, "t", name + "." + fingerprint + ".json");
        }

        /// <summary>지금의 목록 (없거나 읽지 못하면 null).</summary>
        public TableManifest ReadManifest()
        {
            try
            {
                return File.Exists(ManifestPath) ? TableManifest.Parse(File.ReadAllText(ManifestPath, Utf8)) : null;
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>받아 둔 표의 글 (없으면 null). 지문은 부르는 쪽이 본다.</summary>
        public string ReadTable(string name, string fingerprint)
        {
            try
            {
                string p = TablePath(name, fingerprint);
                return File.Exists(p) ? File.ReadAllText(p, Utf8) : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>
        /// 새 묶음을 들인다: <paramref name="texts"/>(앱의 표와 다른 표의 글, 지문은 부르는 쪽이 이미 확인함)를 쓰고, 목록을 바꾸고,
        /// 새 목록이 가리키지 않는 표 파일은 지운다.
        /// </summary>
        public void Commit(TableManifest manifest, IDictionary<string, string> texts)
        {
            Directory.CreateDirectory(Path.Combine(_dir, "t"));
            var keep = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in texts)
            {
                string fp;
                if (!manifest.Tables.TryGetValue(kv.Key, out fp)) throw new ArgumentException("목록에 없는 표: " + kv.Key);
                string p = TablePath(kv.Key, fp);
                keep.Add(Path.GetFileName(p));
                if (!File.Exists(p)) WriteAtomic(p, kv.Value);
            }
            WriteAtomic(ManifestPath, manifest.ToJson());
            foreach (string f in Directory.GetFiles(Path.Combine(_dir, "t")))
            {
                if (keep.Contains(Path.GetFileName(f))) continue;
                try
                {
                    File.Delete(f);
                }
                catch (IOException)
                {
                    // 지우지 못한 옛 파일은 다음에 지운다
                }
            }
        }

        /// <summary>받아 둔 표를 모두 지운다 (앱의 표로 돌아간다).</summary>
        public void Clear()
        {
            if (File.Exists(ManifestPath)) File.Delete(ManifestPath);
            string t = Path.Combine(_dir, "t");
            if (Directory.Exists(t)) Directory.Delete(t, true);
        }

        static void WriteAtomic(string path, string text)
        {
            string tmp = path + ".tmp";
            byte[] bytes = Utf8.GetBytes(text);
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (!File.Exists(path))
            {
                File.Move(tmp, path);
                return;
            }
            try
            {
                File.Replace(tmp, path, null);
            }
            catch (Exception e) when (e is PlatformNotSupportedException || e is IOException || e is UnauthorizedAccessException)
            {
                File.Delete(path);
                File.Move(tmp, path);
            }
        }
    }

    public enum TableOrigin
    {
        /// <summary>앱에 든 표.</summary>
        Bundled,
        /// <summary>받아 둔 표 (원격).</summary>
        Cached,
    }

    /// <summary>쓸 표 묶음.</summary>
    public sealed class TableChoice
    {
        public TableSet Tables;
        public TableManifest Manifest;
        public TableOrigin Origin;
        /// <summary>왜 이것을 골랐는가 (받아 둔 표를 쓰지 않은 까닭 등).</summary>
        public string Note;
    }

    public enum TableUpdateStatus
    {
        /// <summary>새 묶음을 받아 검사를 지나 들였다 (<see cref="TableUpdateResult.Choice"/>).</summary>
        Updated,
        /// <summary>원격 묶음이 지금 것보다 새롭지 않다.</summary>
        UpToDate,
        /// <summary>원격 묶음이 더 높은 앱을 바란다 (받지 않았다).</summary>
        NeedAppUpdate,
        /// <summary>받지 못했거나, 지문이 틀렸거나, 검사를 지나지 못했다 (지금 것을 그대로 쓴다).</summary>
        Failed,
    }

    public sealed class TableUpdateResult
    {
        public TableUpdateStatus Status;
        /// <summary>Updated면 새로 쓸 묶음, 아니면 null.</summary>
        public TableChoice Choice;
        public string Note;
        /// <summary>원격에서 받은 표의 수.</summary>
        public int Downloaded;
    }

    /// <summary>
    /// 원격 표 (Direction/08 1장: "앱에는 기본 표를 넣고, 켤 때 버전을 보고 새 표가 있으면 받아 쓴다").
    /// <list type="number">
    /// <item><see cref="Choose"/>: 켤 때. 앱에 든 표가 기본이고, 받아 둔 표는 묶음 판이 더 크고, 앱의 판이 <c>min_app</c> 이상이고,
    /// 모든 지문이 맞고, 표 검사(<see cref="Accept"/>)를 지날 때만 쓴다. 하나라도 어긋나면 앱에 든 표로 돌아간다.</item>
    /// <item><see cref="UpdateAsync"/>: 원격 목록을 받아 지금 것보다 새 묶음이면 바뀐 표만 받고, 지문과 검사를 지나면 <see cref="TableCache"/>에 들인다.
    /// 새 묶음을 바로 쓸지 다음에 켤 때 쓸지는 부르는 쪽(PD.Game)이 정한다.</item>
    /// </list>
    /// </summary>
    public static class RemoteTables
    {
        /// <summary>켤 때 쓸 표를 고른다.</summary>
        public static TableChoice Choose(TableBundle app, TableCache cache, string appVersion)
        {
            TableManifest cm = cache != null ? cache.ReadManifest() : null;
            if (cm == null) return Bundled(app, "받아 둔 표가 없다");
            if (cm.Bundle <= app.Manifest.Bundle) return Bundled(app, "앱의 표(묶음 " + app.Manifest.Bundle + ")가 받아 둔 표(묶음 " + cm.Bundle + ")보다 낮지 않다");
            if (!AppVersion.IsValid(appVersion) || AppVersion.Compare(appVersion, cm.MinApp) < 0) return Bundled(app, "앱의 판 " + appVersion + "이 받아 둔 표가 바라는 " + cm.MinApp + "보다 낮다");
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in cm.Tables)
            {
                string text = Known(app, cache, kv.Key, kv.Value);
                if (text == null) return Bundled(app, "받아 둔 표 " + kv.Key + "가 없거나 지문이 다르다");
                texts[kv.Key] = text;
            }
            TableSet t;
            string why;
            if (!Build(texts, out t, out why) || !Accept(t, out why)) return Bundled(app, "받아 둔 표를 쓰지 않는다: " + why);
            return new TableChoice { Tables = t, Manifest = cm, Origin = TableOrigin.Cached, Note = "받아 둔 표 (묶음 " + cm.Bundle + ")" };
        }

        /// <summary>원격 표를 확인하고 새 묶음이면 받아 들인다. 실패해도 지금 쓰는 표는 그대로다.</summary>
        public static async Task<TableUpdateResult> UpdateAsync(ITableSource source, TableBundle app, TableCache cache, TableChoice current, string appVersion, CancellationToken ct)
        {
            string text;
            try
            {
                text = await source.GetManifestAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                return Fail("원격 목록을 받지 못했다: " + e.Message, 0);
            }
            TableManifest rm;
            try
            {
                rm = TableManifest.Parse(text);
            }
            catch (InvalidDataException e)
            {
                return Fail(e.Message, 0);
            }
            if (rm.Bundle <= current.Manifest.Bundle)
                return new TableUpdateResult { Status = TableUpdateStatus.UpToDate, Note = "원격 묶음 " + rm.Bundle + ", 지금 묶음 " + current.Manifest.Bundle };
            if (!AppVersion.IsValid(appVersion) || AppVersion.Compare(appVersion, rm.MinApp) < 0)
                return new TableUpdateResult { Status = TableUpdateStatus.NeedAppUpdate, Note = "원격 묶음 " + rm.Bundle + "은 앱 " + rm.MinApp + " 이상을 바란다 (지금 " + appVersion + ")" };
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            int downloaded = 0;
            foreach (var kv in rm.Tables)
            {
                string t = Known(app, cache, kv.Key, kv.Value);
                if (t == null)
                {
                    try
                    {
                        t = await source.GetTableAsync(kv.Key, kv.Value, ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception e)
                    {
                        return Fail("표 " + kv.Key + "를 받지 못했다: " + e.Message, downloaded);
                    }
                    downloaded++;
                    if (!FingerprintIs(t, kv.Value)) return Fail("받은 표 " + kv.Key + "의 지문이 목록과 다르다", downloaded);
                }
                texts[kv.Key] = t;
            }
            TableSet ts;
            string why;
            if (!Build(texts, out ts, out why) || !Accept(ts, out why)) return Fail("받은 묶음을 쓰지 않는다: " + why, downloaded);
            var keep = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in rm.Tables)
            {
                string afp;
                if (!app.Manifest.Tables.TryGetValue(kv.Key, out afp) || afp != kv.Value) keep[kv.Key] = texts[kv.Key];   // 앱의 표와 같은 표는 따로 두지 않는다
            }
            cache.Commit(rm, keep);
            return new TableUpdateResult
            {
                Status = TableUpdateStatus.Updated, Downloaded = downloaded, Note = "묶음 " + rm.Bundle + "을 들였다 (받은 표 " + downloaded + "개)",
                Choice = new TableChoice { Tables = ts, Manifest = rm, Origin = TableOrigin.Cached, Note = "받은 표 (묶음 " + rm.Bundle + ")" },
            };
        }

        /// <summary>
        /// 쓸 수 있는 표 묶음인가: HTML의 표 검사(<see cref="TableCheck"/>)에 틀린 곳이 없고, C#의 규칙·던전·핀볼이 표를 읽을 수 있다.
        /// </summary>
        public static bool Accept(TableSet t, out string why)
        {
            try
            {
                List<string> errs = TableCheck.Errors(t);
                if (errs.Count > 0)
                {
                    why = "표 검사: " + errs[0] + (errs.Count > 1 ? " 외 " + (errs.Count - 1) + "개" : "");
                    return false;
                }
                RulesJson.DbFromTables(t);
                DungeonJson.CfgFromTables(t);
                PinballJson.CfgFromTables(t);
            }
            catch (Exception e)
            {
                why = "표를 읽지 못했다: " + e.Message;
                return false;
            }
            why = null;
            return true;
        }

        /// <summary>이미 가진 글: 앱의 표와 지문이 같으면 그 글(앱의 목록은 빌드 때 테스트로 확인), 아니면 받아 둔 글을 지문을 보고.</summary>
        static string Known(TableBundle app, TableCache cache, string name, string fp)
        {
            string afp;
            if (app.Manifest.Tables.TryGetValue(name, out afp) && afp == fp) return app.Text(name);
            string t = cache != null ? cache.ReadTable(name, fp) : null;
            return t != null && FingerprintIs(t, fp) ? t : null;
        }

        static bool FingerprintIs(string text, string fp)
        {
            try
            {
                return text != null && TableFingerprint.Of(TableJson.Parse(text)) == fp;
            }
            catch (Exception)
            {
                return false;
            }
        }

        static bool Build(Dictionary<string, string> texts, out TableSet t, out string why)
        {
            try
            {
                t = TableSet.FromJson(texts);
                why = null;
                return true;
            }
            catch (Exception e)
            {
                t = null;
                why = e.Message;
                return false;
            }
        }

        static TableChoice Bundled(TableBundle app, string note)
        {
            return new TableChoice { Tables = app.Tables(), Manifest = app.Manifest, Origin = TableOrigin.Bundled, Note = note };
        }

        static TableUpdateResult Fail(string note, int downloaded)
        {
            return new TableUpdateResult { Status = TableUpdateStatus.Failed, Note = note, Downloaded = downloaded };
        }
    }
}
