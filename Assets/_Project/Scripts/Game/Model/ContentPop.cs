using System;
using System.Collections.Generic;

namespace PD.Game
{
    /// <summary>
    /// 지속 콘텐츠의 팝업 하나 (HTML game.js의 <c>openPop(title, bodyHtml, buttons, sticky, claimList)</c>).
    /// <see cref="Body"/>는 HTML과 같은 글(테스트가 견준다), 화면은 Kind마다의 칸으로 그린다.
    /// </summary>
    public sealed class ContentPop
    {
        public string Kind;         // idle, mission, attend, codex, reward
        public string Title;
        public string Body;
        public List<ContentPopButton> Buttons = new List<ContentPopButton>();
        public bool Sticky;
        public bool ClaimList;

        // ── reward, idle의 보상 줄 ──
        /// <summary>보상 줄 (아이콘 이름, 이름, 수의 글). 없으면 빈 목록.</summary>
        public List<PopRewardRow> Rows = new List<PopRewardRow>();
        /// <summary>한 줄 글 (예: "받은 것이 없습니다.", "1-1을 깨면 보상이 쌓입니다.").</summary>
        public string Line;
        /// <summary>작은 글 (popnote).</summary>
        public string Note;

        // ── idle ──
        public double BarPct;
        public string TimeText;     // <b>쌓인 시간</b>
        public string MaxText;      // " / 12:00 · 가득"

        // ── mission, codex의 탭 ──
        public List<PopTab> Tabs = new List<PopTab>();
        public List<PopTier> Tiers = new List<PopTier>();
        public double TierBarPct;
        public List<PopListRow> List = new List<PopListRow>();

        // ── codex (업적) ──
        public List<PopTab> Groups = new List<PopTab>();

        // ── attend ──
        public List<PopAttendCell> Cells = new List<PopAttendCell>();
    }

    public sealed class ContentPopButton
    {
        public string Label;
        public bool Main;
        public bool Disabled;
        public Action Fn;
    }

    public sealed class PopRewardRow
    {
        public string Ico;
        public string Name;
        public string Value;
    }

    public sealed class PopTab
    {
        public string Key;
        public string Label;
        public bool On;
        public bool Dot;
    }

    /// <summary>미션의 단계 상자 버튼 (<c>.mstier button</c>).</summary>
    public sealed class PopTier
    {
        public double Pt;
        public string Cls;          // got, open, "" (+ " big")
        public double LeftPct;
        public string Title;        // 보상 줄 (rewardRows)
        public string Mark;         // ✓ 또는 ▣
    }

    /// <summary>미션·업적 목록의 한 줄.</summary>
    public sealed class PopListRow
    {
        public string Name;
        public string Small;
        /// <summary>업적의 막대 % (미션은 NaN).</summary>
        public double BarPct = double.NaN;
        /// <summary>버튼: done(완료, 꺼짐), claim(받기), go(가기), step(업적의 "n단계" 흐린 글), none.</summary>
        public string Btn;
        public string BtnText;
        /// <summary>claim: 미션 id 또는 업적 id. go: 갈 곳.</summary>
        public string Arg;
    }

    public sealed class PopAttendCell
    {
        public double Day;
        public string Cls;          // "d7 " + got / today / ""
        public string Reward;
    }

    /// <summary>잭팟 띠 (로비의 #jpBand: 숨김, on, #jpTxt, #jpSub / 핀볼의 #jpStrip: 숨김, 글).</summary>
    public sealed class JpBandView
    {
        public bool Hidden;
        public bool On;
        public string Txt;
        public string Sub;
        /// <summary>#jpSub의 HTML (남은 시간 + 선물 받기).</summary>
        public string SubHtml;
        public bool Gift;
        public bool StripHidden;
        public string StripText;
    }
}
