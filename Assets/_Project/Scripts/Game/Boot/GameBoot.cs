using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PD.Core;
using PD.Core.Rules;
using PD.Data;
using PD.Save;

namespace PD.Game
{
    /// <summary>켜기에 넘기는 것. 유니티에서는 Boot 장면(<c>BootScreen</c>)이 채운다.</summary>
    public sealed class BootInput
    {
        /// <summary>앱에 든 표와 그 목록.</summary>
        public TableBundle App;
        /// <summary>받아 둔 표의 폴더 (null이나 빈 글이면 앱의 표만 쓴다). 유니티: <c>Application.persistentDataPath/tables</c>.</summary>
        public string CacheDir;
        /// <summary>저장 폴더. 유니티: <c>Application.persistentDataPath</c>.</summary>
        public string SaveDir;
        /// <summary>앱의 판 (<c>Application.version</c>). 받아 둔 표의 <c>min_app</c>과 견준다.</summary>
        public string AppVersion;
        /// <summary>규칙에 넘기는 난수 (null이면 <see cref="GameRandom.FromClock"/>).</summary>
        public IRandom Rand;
    }

    /// <summary>켜기의 결과: 게임(<see cref="Session"/>) 또는 게임을 열지 않는 까닭(<see cref="Fatal"/>).</summary>
    public sealed class BootResult
    {
        /// <summary>표에 틀린 곳이 있을 때 보이는 제목 (HTML <c>&lt;h1&gt;표에 틀린 곳이 있습니다&lt;/h1&gt;</c>).</summary>
        public const string FatalTitle = "표에 틀린 곳이 있습니다";

        /// <summary>게임. <see cref="Fatal"/>이 있으면 null.</summary>
        public GameSession Session;
        /// <summary>게임을 열지 않는 까닭 (HTML <c>Rules.validate(DB)</c>의 글. 표를 읽다 멈추면 그 글 하나). 열면 null.</summary>
        public List<string> Fatal;
        /// <summary>켜는 동안 있었던 일 (기록에 남길 글: 고른 표, 저장을 가져온 곳).</summary>
        public readonly List<string> Notes = new List<string>();
        /// <summary>켜자마자 저장을 썼는가 (HTML: 저장이 없었으면 새 저장을 그 자리에서 쓴다).</summary>
        public bool FlushedOnStart;

        public bool Ok
        {
            get { return Session != null; }
        }
    }

    /// <summary>
    /// 켜기 (HTML game.js의 앞머리와 <c>start()</c>의 저장 부분을 같은 차례로):
    /// <list type="number">
    /// <item>표를 고른다: 앱에 든 표가 기본, 받아 둔 표는 조건을 다 맞출 때만 (<see cref="RemoteTables.Choose"/>, U3-b).</item>
    /// <item>표를 검사한다 (<c>Rules.validate(DB)</c> = <see cref="TableCheck.Errors(TableSet)"/>). 틀린 곳이 있으면 게임을 열지 않고 그 글을 보인다 (01 예외 17, 18).</item>
    /// <item>규칙·던전·핀볼의 표를 만든다 (<c>createDb</c>, <c>DB.dungeon</c>, <c>DB.pinball</c>).</item>
    /// <item>저장을 읽는다: <c>save = readSave() || Rules.newSave(DB)</c> (<see cref="SaveStore.Load"/>: 옮기기와 되살리기를 더했다).
    /// 읽다가 멈추면(HTML <c>readSave</c>의 catch) 새 저장으로 시작한다.</item>
    /// <item>저장 파일이 없었거나 비었거나 읽다가 멈췄으면 새 저장을 그 자리에서 쓴다
    /// (<c>if (!storageOk || !localStorage.getItem(KEY)) flushSave()</c>: 시작 지급은 한 번이다).</item>
    /// </list>
    /// 지속 콘텐츠의 <c>Content.norm</c>, <c>Content.touch</c>(끈 동안의 시간)는 U5에서 이 뒤에 붙인다.
    /// 원격 표 받기(<see cref="RemoteTables.UpdateAsync"/>)는 서버가 정해지면 화면 쪽이 켠 뒤에 부른다. UnityEngine을 쓰지 않는다.
    /// 확인: Tests/Golden/u4a_boot.json.
    /// </summary>
    public static class GameBoot
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        public static BootResult Start(BootInput input, double nowMs)
        {
            if (input == null) throw new ArgumentNullException("input");
            if (input.App == null) throw new ArgumentException("앱의 표가 없다", "input");
            var r = new BootResult();
            IRandom rand = input.Rand ?? GameRandom.FromClock();

            // 1. 표 고르기
            TableCache cache = string.IsNullOrEmpty(input.CacheDir) ? null : new TableCache(input.CacheDir);
            TableChoice choice;
            try
            {
                choice = RemoteTables.Choose(input.App, cache, input.AppVersion);
            }
            catch (Exception e)
            {
                return Fail(r, "표를 읽지 못했다: " + e.Message);
            }
            r.Notes.Add("표: " + (choice.Origin == TableOrigin.Bundled ? "앱의 표" : "받아 둔 표") + " (묶음 " + choice.Manifest.Bundle + "). " + choice.Note);

            // 2. 표 검사 (HTML: 틀린 곳이 있으면 게임을 열지 않는다)
            List<string> errors;
            try
            {
                errors = TableCheck.Errors(choice.Tables);
            }
            catch (TableShapeException e)
            {
                return Fail(r, e.Message);
            }
            if (errors.Count > 0)
            {
                r.Fatal = errors;
                return r;
            }

            // 3. 규칙·던전·핀볼의 표
            var s = new GameSession { App = input.App, Cache = cache, AppVersion = input.AppVersion, Tables = choice, Rand = rand };
            try
            {
                s.Db = RulesJson.DbFromTables(choice.Tables);
                s.Dungeon = DungeonJson.CfgFromTables(choice.Tables);
                s.Pinball = PinballJson.CfgFromTables(choice.Tables);
                s.View = ViewJson.CfgFromTables(choice.Tables);
            }
            catch (Exception e)
            {
                return Fail(r, "표를 읽지 못했다: " + e.Message);
            }

            // 4. 저장 읽기: readSave() || Rules.newSave(DB)
            s.Store = new SaveStore(input.SaveDir);
            bool storageOk = true;
            string raw = null;
            try
            {
                raw = File.Exists(s.Store.MainPath) ? File.ReadAllText(s.Store.MainPath, Utf8) : null;   // localStorage.getItem(KEY)
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                storageOk = false;
            }
            try
            {
                s.Loaded = s.Store.Load(s.Db, rand);
            }
            catch (Exception e)
            {
                // readSave의 catch: storageOk = false, 새 저장. 읽지 못한 파일은 남겨 둔다 (다음 쓰기가 본 파일을 덮는다)
                storageOk = false;
                bool kept = KeepBad(s.Store);
                s.Loaded = new SaveLoadResult { Save = GameRules.NewSave(s.Db, rand), Source = SaveSource.New, KeptBad = kept, Problem = "저장을 읽다가 멈췄다: " + e.Message };
            }
            s.Save = s.Loaded.Save;
            r.Notes.Add("저장: " + SourceText(s.Loaded));

            // 5. 저장이 없었으면 새 저장을 그 자리에서 쓴다
            s.Saver = new SaveClock(delegate { s.Store.Write(s.Save); });
            if (!storageOk || string.IsNullOrEmpty(raw))
            {
                s.Saver.Flush(nowMs);
                r.FlushedOnStart = true;
                if (!s.Saver.StorageOk) r.Notes.Add("저장을 쓰지 못했다: " + s.Saver.LastError.Message);
            }
            r.Session = s;
            return r;
        }

        static BootResult Fail(BootResult r, string message)
        {
            r.Fatal = new List<string> { message };
            return r;
        }

        static bool KeepBad(SaveStore store)
        {
            try
            {
                if (!File.Exists(store.MainPath)) return false;
                File.Copy(store.MainPath, store.BadPath, true);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        static string SourceText(SaveLoadResult l)
        {
            string t = l.Source == SaveSource.Main ? "저장 파일" : l.Source == SaveSource.Recovered ? "되살린 저장 (.tmp 또는 .bak)" : "새 저장";
            if (l.Migrated > 0) t += ", 버전 " + l.Migrated + "번 올림";
            if (l.KeptBad) t += ", 읽지 못한 파일은 pd.save.bad.json에 남김";
            if (l.Problem != null) t += " (" + l.Problem + ")";
            return t;
        }
    }
}
