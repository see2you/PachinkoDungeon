using System;
using System.IO;
using System.Text;
using PD.Core;
using PD.Core.Rules;

namespace PD.Save
{
    /// <summary>저장을 어디서 가져왔는가.</summary>
    public enum SaveSource
    {
        /// <summary>본 파일 (<see cref="SaveStore.MainPath"/>).</summary>
        Main,
        /// <summary>본 파일이 없거나 JSON이 망가져서, 쓰다가 남은 새 파일(.tmp)이나 그 앞의 저장(.bak).</summary>
        Recovered,
        /// <summary>읽을 저장이 없어 새로 만들었다 (HTML <c>readSave() || newSave(DB)</c>). 부르는 쪽이 바로 쓴다 (시작 지급은 한 번이다).</summary>
        New,
    }

    public sealed class SaveLoadResult
    {
        public SaveState Save;
        public SaveSource Source;
        /// <summary>본 파일을 읽지 못해 <see cref="SaveStore.BadPath"/>에 남겨 두었는가 (다음 쓰기가 본 파일을 덮는다).</summary>
        public bool KeptBad;
        /// <summary>올린 버전의 수 (<see cref="SaveMigrator"/>).</summary>
        public int Migrated;
        /// <summary>읽지 못한 까닭 (없으면 null).</summary>
        public string Problem;
    }

    /// <summary>
    /// 저장 파일 (HTML은 브라우저 저장소의 <c>pd.save</c> 한 칸에 <c>JSON.stringify(save)</c>를 통째로 쓴다. 여기는 폴더 하나의 파일).
    /// 폴더는 부르는 쪽(PD.Game)이 준다 (유니티의 <c>Application.persistentDataPath</c>). UnityEngine을 쓰지 않는다.
    /// <list type="bullet">
    /// <item>쓰기: 새 글을 <c>.tmp</c>에 다 쓰고 디스크에 내린 뒤 본 파일과 바꾼다 (앞의 본 파일은 <c>.bak</c>). 쓰다가 앱이 꺼져도 본 파일이 반쯤 쓰인 채로 남지 않는다.</item>
    /// <item>읽기: 본 파일 → 옮기기(<see cref="SaveMigrator"/>) → <see cref="GameRules.LoadSave(RulesDb, JsNode, IRandom)"/>.
    /// 읽지 못하면 HTML처럼 새 저장으로 시작하되, 본 파일은 <c>pd.save.bad.json</c>에 남긴다.
    /// 본 파일이 없거나 JSON이 망가졌으면(쓰다가 끊긴 것) <c>.tmp</c>, <c>.bak</c>의 차례로 읽어 본다. 버전이 다르거나 모양이 틀려 LoadSave가 거절한 저장은 <c>.bak</c>로 바꾸지 않는다 (HTML과 같게 새로 시작).</item>
    /// </list>
    /// </summary>
    public sealed class SaveStore
    {
        /// <summary>본 파일의 이름 (HTML <c>SAVE_KEY</c> 'pd.save').</summary>
        public const string FileName = "pd.save.json";

        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        readonly string _dir;
        readonly SaveMigrator _migrator;

        public SaveStore(string directory, SaveMigrator migrator = null)
        {
            if (string.IsNullOrEmpty(directory)) throw new ArgumentException("저장 폴더가 없다", "directory");
            _dir = directory;
            _migrator = migrator ?? SaveMigrator.Default;
        }

        public string Directory
        {
            get { return _dir; }
        }

        public string MainPath
        {
            get { return Path.Combine(_dir, FileName); }
        }

        public string TempPath
        {
            get { return MainPath + ".tmp"; }
        }

        public string BackupPath
        {
            get { return MainPath + ".bak"; }
        }

        public string BadPath
        {
            get { return Path.Combine(_dir, "pd.save.bad.json"); }
        }

        /// <summary>본 파일이 있는가 (HTML <c>localStorage.getItem(SAVE_KEY)</c>가 있는가).</summary>
        public bool Exists
        {
            get { return File.Exists(MainPath); }
        }

        /// <summary>저장을 쓴다 (<c>flushSave</c>). 쓴 글을 돌려준다.</summary>
        public string Write(SaveState save)
        {
            string json = SaveJson.Stringify(save);
            WriteText(json);
            return json;
        }

        /// <summary>글 그대로 쓴다 (본 파일과 바꾸는 방법은 <see cref="Write"/>와 같다).</summary>
        public void WriteText(string json)
        {
            System.IO.Directory.CreateDirectory(_dir);
            string tmp = TempPath, main = MainPath, bak = BackupPath;
            byte[] bytes = Utf8.GetBytes(json);
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (!File.Exists(main))
            {
                File.Move(tmp, main);
                return;
            }
            try
            {
                File.Replace(tmp, main, bak);
            }
            catch (Exception e) when (e is PlatformNotSupportedException || e is IOException || e is UnauthorizedAccessException)
            {
                // File.Replace를 못 쓰는 곳: 앞의 본 파일을 .bak로 베끼고 바꾼다 (그 사이에 꺼지면 다음 읽기가 .tmp를 쓴다)
                File.Copy(main, bak, true);
                File.Delete(main);
                File.Move(tmp, main);
            }
        }

        /// <summary>
        /// 저장을 읽는다. 읽을 것이 없으면 새 저장 (<see cref="SaveSource.New"/>: 부르는 쪽이 바로 <see cref="Write"/>한다).
        /// <paramref name="rand"/>는 <see cref="GameRules.LoadSave(RulesDb, JsNode, IRandom)"/>와 <see cref="GameRules.NewSave"/>에 넘긴다.
        /// </summary>
        public SaveLoadResult Load(RulesDb db, IRandom rand)
        {
            var r = new SaveLoadResult();
            string text = ReadOrNull(MainPath);
            if (text != null)
            {
                bool parsed;
                int migrated;
                SaveState s = Decode(db, text, rand, out parsed, out migrated, out r.Problem);
                if (s != null)
                {
                    r.Save = s;
                    r.Source = SaveSource.Main;
                    r.Migrated = migrated;
                    return r;
                }
                File.WriteAllText(BadPath, text, Utf8);
                r.KeptBad = true;
                if (!parsed && TryRecover(db, rand, r, false)) return r;
            }
            else if (TryRecover(db, rand, r, true)) return r;
            r.Save = GameRules.NewSave(db, rand);
            r.Source = SaveSource.New;
            return r;
        }

        bool TryRecover(RulesDb db, IRandom rand, SaveLoadResult r, bool mainMissing)
        {
            // 본 파일이 없으면 바꾸는 사이에 끊긴 것: .tmp가 다 쓰인 새 저장이다 (반쯤 쓰인 JSON 객체는 읽히지 않는다)
            string[] paths = mainMissing ? new[] { TempPath, BackupPath } : new[] { BackupPath };
            foreach (string p in paths)
            {
                string text = ReadOrNull(p);
                if (text == null) continue;
                bool parsed;
                int migrated;
                string problem;
                SaveState s = Decode(db, text, rand, out parsed, out migrated, out problem);
                if (s == null) continue;
                r.Save = s;
                r.Source = SaveSource.Recovered;
                r.Migrated = migrated;
                return true;
            }
            return false;
        }

        /// <summary>글 → JSON → 옮기기 → LoadSave. 못 읽으면 null.</summary>
        public SaveState Decode(RulesDb db, string text, IRandom rand, out bool parsed, out int migrated, out string problem)
        {
            migrated = 0;
            problem = null;
            JsNode node;
            parsed = JsJson.TryParse(text, out node);
            if (!parsed)
            {
                problem = "JSON이 아니다";
                return null;
            }
            JsNode up = _migrator.Migrate(node, out migrated);
            if (up == null)
            {
                problem = "버전을 올리지 못했다";
                return null;
            }
            SaveState s = GameRules.LoadSave(db, up, rand);
            if (s == null) problem = "버전이 다르거나 모양이 틀렸다";
            return s;
        }

        static string ReadOrNull(string path)
        {
            try
            {
                return File.Exists(path) ? File.ReadAllText(path, Utf8) : null;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
