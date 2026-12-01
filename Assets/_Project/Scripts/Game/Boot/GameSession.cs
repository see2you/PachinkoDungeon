using PD.Core;
using PD.Core.Dungeon;
using PD.Core.Pinball;
using PD.Core.Rules;
using PD.Data;
using PD.Save;

namespace PD.Game
{
    /// <summary>
    /// 켠 동안의 게임 하나 (HTML game.js의 <c>DB</c>, <c>CFG</c>, <c>DCFG</c>, <c>save</c>와 저장 쓰기).
    /// <see cref="GameBoot.Start"/>가 만든다. 화면(장면)은 이것을 읽고 규칙(<see cref="GameRules"/> 등)을 부른다. UnityEngine을 쓰지 않는다.
    /// </summary>
    public sealed class GameSession
    {
        /// <summary>앱에 든 표 (원격 표를 받을 때 견준다).</summary>
        public TableBundle App;
        /// <summary>받아 둔 표 (폴더가 없으면 null).</summary>
        public TableCache Cache;
        /// <summary>앱의 판 (<c>Application.version</c>).</summary>
        public string AppVersion;
        /// <summary>지금 쓰는 표 묶음 (앱의 표 또는 받아 둔 표).</summary>
        public TableChoice Tables;
        /// <summary>규칙의 표 (HTML <c>DB = Rules.createDb(PD_DATA)</c>).</summary>
        public RulesDb Db;
        /// <summary>던전의 설정 (HTML <c>DCFG = DB.dungeon</c>).</summary>
        public DungeonCfg Dungeon;
        /// <summary>핀볼의 설정 (HTML <c>CFG = DB.pinball</c>).</summary>
        public PinballCfg Pinball;
        /// <summary>화면의 설정 (HTML <c>VIEW = DB.view</c>의 덱 무대와 자리, 등급·캐릭터의 색, 시험 모드).</summary>
        public ViewCfg View;
        /// <summary>저장되는 것 전부 (HTML <c>save</c>).</summary>
        public SaveState Save;
        /// <summary>저장 파일.</summary>
        public SaveStore Store;
        /// <summary>켤 때 저장을 어디서 가져왔는가.</summary>
        public SaveLoadResult Loaded;
        /// <summary>저장을 쓰는 때.</summary>
        public SaveClock Saver;
        /// <summary>규칙에 넘기는 난수 (HTML <c>Math.random</c>).</summary>
        public IRandom Rand;

        /// <summary>방금 끝난 던전과 연속 진행 (HTML의 전역 <c>lastRun</c>, <c>chain</c>). 던전 화면이 나갈 때 넣고, 정산이 첫 클리어 줄에 쓴다. 저장하지 않는다.</summary>
        public DungeonSession.LastRunInfo LastRun;
        public DungeonSession.ChainInfo Chain;

        /// <summary>지금 켜진 던전 장면의 한 판 (없으면 null). 1초마다의 지속 콘텐츠(연속 진행의 최고, 배수 최대)가 본다.</summary>
        public DungeonSession ActiveDungeon;

        /// <summary>던전 장면이 켜지면 들어갈 반복 던전·탑의 판 (도전 화면의 출격·도전, U5-c2). null이면 본 진행의 출격. 던전 장면이 받으면 비운다.</summary>
        public ContentRunReq ContentRun;
        /// <summary>반복 던전·탑의 결과에서 "닫기": 로비 장면이 켜지면 열 도전 화면 (rd 또는 tower, HTML setPhase). 로비가 받으면 비운다.</summary>
        public string ContentBack;
        /// <summary>rd로 돌아갈 때의 던전과 단계 (HTML <c>rdNow</c>).</summary>
        public string ContentBackDungeon;
        public double ContentBackTier;
        /// <summary>
        /// 다른 장면에서 판 사이 화면으로 갈 때 로비 장면이 켜지면 열 화면 (gacha, chars, inv: 던전 종료의 "덱을 키워 보자", 정산의 [뽑기], U4-f6).
        /// HTML은 한 페이지라 <c>setPhase(그 화면)</c>이다. 유니티의 판 사이 화면은 로비 장면 위의 덮개라 로비를 켜고 연다. 로비가 받으면 비운다.
        /// </summary>
        public string MetaOpen;

        /// <summary>바뀐 것이 있다 (1초 안에 쓴다).</summary>
        public void Touch()
        {
            Saver.Touch();
        }

        /// <summary>지금 쓴다.</summary>
        public void SaveNow(double nowMs)
        {
            Saver.Flush(nowMs);
        }
    }
}
