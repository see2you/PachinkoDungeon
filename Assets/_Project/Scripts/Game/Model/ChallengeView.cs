using System;
using System.Collections.Generic;
using System.Text;
using PD.Core;
using PD.Core.Content;
using PD.Core.Dungeon;
using PD.Core.Rules;

namespace PD.Game
{
    /// <summary>도전 화면의 카드 하나 (골드 던전, 장비 던전, 끝없는 탑, 주간 보스).</summary>
    public sealed class ChallengeCard
    {
        public string Id;
        public string Img;
        public string Name;
        public string Desc;
        public string Tag;
        public bool Locked;
        public bool Dot;
    }

    /// <summary>반복 던전의 단계 줄 하나.</summary>
    public sealed class RdTierItem
    {
        public double Tier;
        public bool Lock;
        public bool Sel;
        public string Text;      // "3단계 ✓" 등
        public string Small;     // "권장 1,234"
    }

    /// <summary>던전에 들어가는 반복 던전·탑 한 판 (HTML <c>startRun(cx)</c>의 cx).</summary>
    public sealed class ContentRunReq
    {
        public bool Tower;
        public double Floor = double.NaN;
        public string Dungeon;
        public double Tier = double.NaN;
        public string Part;
        /// <summary>탑을 이어 오를 때 캐릭터마다 이미 쓴 컷인 수 (HTML <c>cx.cutins</c>, TW-7). 처음 도전이면 null.</summary>
        public List<double> Cutins;
    }

    /// <summary>
    /// 도전 화면(scr_challenge)과 반복 던전(scr_rd), 끝없는 탑(scr_tower). HTML game.js의 <c>renderChallenge</c>, <c>openRd</c>, <c>renderRd</c>, <c>rdStart</c>,
    /// <c>renderTower</c>, <c>towerStart</c>, <c>bindContent</c>의 도전·반복 던전·탑 단추, 큰 버튼(도전에서는 로비, 반복 던전·탑에서는 뒤로)을 옮겼다.
    /// 화면은 칸(<see cref="Cards"/>, <see cref="Tiers"/> …)으로 그리고, HTML의 DOM에 쓴 것은 <see cref="Dom"/>으로 알린다 (테스트가 견준다).
    /// 출격·도전은 <see cref="OnStart"/>로 던전에 넘긴다. UnityEngine을 쓰지 않는다. 확인: Tests/EditMode/U5cChallengeTests.
    /// </summary>
    public sealed class ChallengeView
    {
        readonly ContentLobby _m;
        readonly RulesDb _db;
        readonly SaveState _save;
        readonly IRandom _rand;

        /// <summary>HTML이 DOM에 쓴 것: [html|text|hidden|disabled, id, 값].</summary>
        public Action<string[]> Dom;
        /// <summary>화면이 바뀜: challenge, rd, tower, lobby.</summary>
        public Action<string> OnPhase;
        /// <summary>반복 던전·탑에 들어간다 (던전 장면의 <see cref="DungeonSession.StartContent"/>가 받는다, U5-c2).</summary>
        public Action<ContentRunReq> OnStart;

        public string Phase = "challenge";
        public string RdDungeon = "gold";
        public double RdTier = 1;

        // ── 화면이 그리는 값 ──
        public List<ChallengeCard> Cards = new List<ChallengeCard>();
        public string RdTitle, RdLeft, RdSel, RdGoSub, RdSweepSub, RdNote;
        public bool RdEquip, RdGoOff, RdSweepOff;
        public string RdPart;
        public List<RdTierItem> Tiers = new List<RdTierItem>();
        public string RecText, MyCpText, BandId, BandName, RewardText, RoomsText;
        public string TowerBest, TowerFloorText, TowerFloorSub, TowerGoText;
        public bool TowerNone, TowerGoOff;

        public ChallengeView(ContentLobby m, IRandom rand)
        {
            _m = m;
            _db = m.Db.Rules;
            _save = m.Save;
            _rand = rand;
        }

        void W(string kind, string id, string v)
        {
            if (Dom != null) Dom(new[] { kind, id, v });
        }

        static string S(double x)
        {
            return JsNum.ToString(x);
        }

        static string Fmt(double v)
        {
            return GameRules.FmtNum(v);
        }

        void Toast(string t)
        {
            if (_m.OnToast != null) _m.OnToast(t);
        }

        /// <summary>HTML <c>setPhase(p)</c>의 이 화면 몫: 화면을 바꾸고 그린다 (RENDER[p]).</summary>
        public void SetPhase(string p)
        {
            Phase = p;
            if (OnPhase != null) OnPhase(p);
            if (p == "challenge") RenderChallenge();
            else if (p == "rd") RenderRd();
            else if (p == "tower") RenderTower();
        }

        // ───── 도전 (scr_challenge) ─────

        public void RenderChallenge()
        {
            RdInfo g = ContentRules.RdInfo(_m.Db, _save, "gold"), e = ContentRules.RdInfo(_m.Db, _save, "equip");
            TowerInfo t = ContentRules.TowerInfo(_m.Db, _save);
            Cards = new List<ChallengeCard>
            {
                RdCard("gold", "card_rd_gold.webp", "골드 던전", "골드를 모아 강화에 씁니다", g),
                RdCard("equip", "card_rd_equip.webp", "장비 던전", "고른 파츠의 장비 상자를 모읍니다", e),
                new ChallengeCard
                {
                    Id = "tower", Img = "card_tower.webp", Name = "끝없는 탑", Desc = "한 층씩 오릅니다",
                    Tag = t.Open ? (t.Best != 0 && !double.IsNaN(t.Best) ? S(t.Best) + "층까지 · 다음 " + S(t.Next) + "층" : "1층부터") : "🔒 2-10을 깨면 열린다", Locked = !t.Open,
                },
                new ChallengeCard { Id = "raid", Img = "card_raid.webp", Name = "주간 보스", Desc = "60초 동안 준 피해로 보상", Tag = "준비 중", Locked = true },
            };
            var html = new StringBuilder();
            foreach (ChallengeCard c in Cards)
            {
                html.Append("<button type=\"button\" class=\"chcard").Append(c.Locked ? " locked" : "").Append("\" data-ch=\"").Append(c.Id).Append("\"").Append(c.Locked ? " aria-disabled=\"true\"" : "")
                    .Append("><img src=\"sprites/challenge/").Append(c.Img).Append("\" alt=\"\"><span><b>").Append(c.Name).Append("</b><small>").Append(c.Desc).Append("</small><span class=\"tag\">").Append(c.Tag)
                    .Append("</span></span>").Append(c.Dot ? "<i class=\"dot\"></i>" : "").Append("</button>");
            }
            W("html", "chCards", html.ToString());
        }

        static ChallengeCard RdCard(string id, string img, string name, string desc, RdInfo r)
        {
            return new ChallengeCard
            {
                Id = id, Img = img, Name = name, Desc = desc,
                Tag = r.Open ? "남은 " + r.Left.ToJsString() + "/" + S(r.Max) + (r.Best.Truthy() ? " · " + r.Best.ToJsString() + "단계" : "") : "🔒 1-10을 깨면 열린다",
                Locked = !r.Open, Dot = r.Open && JsOps.Gt(r.Left, 0),
            };
        }

        /// <summary>도전 카드를 누름.</summary>
        public void Card(string id)
        {
            if (id == "gold" || id == "equip")
            {
                if (ContentRules.RdInfo(_m.Db, _save, id).Open) OpenRd(id);
                else Toast("1-10을 깨면 열립니다.");
            }
            else if (id == "tower")
            {
                if (ContentRules.TowerInfo(_m.Db, _save).Open) SetPhase("tower");
                else Toast("2-10을 깨면 열립니다.");
            }
            else Toast("주간 보스는 아직 들어가지 않았습니다.");
        }

        // ───── 반복 던전 (scr_rd, RD-1 ~ RD-13) ─────

        public void OpenRd(string d)
        {
            RdInfo r = ContentRules.RdInfo(_m.Db, _save, d);
            RdDungeon = d;
            RdTier = JsMath.Max(1, JsOps.Or(r.Best, JsNode.Num(1)).ToNumber());
            SetPhase("rd");
        }

        public void RenderRd()
        {
            string d = RdDungeon;
            RdInfo r = ContentRules.RdInfo(_m.Db, _save, d);
            bool eq = d == "equip";
            if (RdTier > r.Top) RdTier = r.Top;
            RdEquip = eq;
            RdPart = r.Part;
            RdTitle = eq ? "장비 던전" : "골드 던전";
            W("text", "rdTitle", RdTitle);
            RdLeft = "남은 " + r.Left.ToJsString() + "/" + S(r.Max);
            W("text", "rdLeft", RdLeft);
            W("hidden", "rdParts", eq ? "0" : "1");
            if (eq)
            {
                var ph = new StringBuilder();
                foreach (string p in RulesDb.Parts)
                    ph.Append("<button type=\"button\" data-part=\"").Append(p).Append("\" class=\"").Append(r.Part == p ? "on" : "").Append("\">{eq:").Append(p).Append("}").Append(PartName(p)).Append("</button>");
                W("html", "rdParts", ph.ToString());
            }
            Tiers = new List<RdTierItem>();
            var th = new StringBuilder();
            double hi = JsMath.Min(r.Cnt, r.Top + 1), best = r.Best.ToNumber();
            for (double t = hi; t >= 1; t--)
            {
                bool lk = t > r.Top;
                TierRow row = GameRules.RdTierRow(_db, d, t);
                var it = new RdTierItem
                {
                    Tier = t, Lock = lk, Sel = t == RdTier, Text = S(t) + "단계 " + (JsOps.Ge(r.Best, t) ? "✓" : t == r.Top ? "다음" : "🔒"),
                    Small = "권장 " + Fmt(row != null ? row.RecCp : 0),
                };
                Tiers.Add(it);
                th.Append("<li><button type=\"button\" data-tier=\"").Append(S(t)).Append("\" class=\"").Append(lk ? "lock" : "").Append(it.Sel ? " sel" : "").Append("\"").Append(lk ? " disabled" : "")
                    .Append("><span>").Append(it.Text).Append("</span><small>").Append(it.Small).Append("</small></button></li>");
            }
            W("html", "rdTiers", th.ToString());
            StageDef st = GameRules.ContentStage(_db, d, RdTier);
            double myCp = GameRules.DeckCp(_db, _save);
            CpBandRow band = GameRules.CpBand(_db, myCp, st.RecCp);
            List<ContentGrant> rw = ContentRules.RdReward(_m.Db, _save, d, RdTier, r.Part);
            var rooms = new List<string>();
            foreach (RoomDef x in st.Rooms) rooms.Add(x.Kind == "boss" ? "보스" : x.Kind == "elite" ? "정예" : "일반");
            RecText = Fmt(st.RecCp);
            MyCpText = Fmt(myCp);
            BandId = band.Id;
            BandName = band.Name;
            RewardText = _m.RewardRows(rw);
            RoomsText = string.Join(" · ", rooms);
            RdSel = "<p class=\"endcp\"><span>권장 <b>" + RecText + "</b></span><span>내 덱 <b>" + MyCpText + "</b> <i class=\"band " + BandId + "\">" + BandName + "</i></span></p>"
                + "<span>보상: " + RewardText + "</span><span>방 셋: " + RoomsText + "</span>";
            W("html", "rdSel", RdSel);
            bool none = JsOps.Lt(r.Left, 1);
            RdGoOff = none;
            RdSweepOff = none || best < 1;
            W("disabled", "rdGo", none ? "1" : "0");
            W("disabled", "rdSweep", RdSweepOff ? "1" : "0");
            W("disabled", "rdSweepAll", RdSweepOff ? "1" : "0");
            RdGoSub = S(RdTier) + "단계";
            W("html", "rdGo", "출격<small>" + RdGoSub + "</small>");
            RdSweepSub = r.Best.Truthy() ? r.Best.ToJsString() + "단계" : "깬 단계 없음";
            W("html", "rdSweep", "소탕<small>" + RdSweepSub + "</small>");
            RdNote = none ? "내일 오전 5시에 다시 " + S(r.Max) + "번 찹니다." : "이긴 판과 소탕만 횟수를 씁니다. 진 판은 횟수를 쓰지 않습니다.";
            W("text", "rdNote", RdNote);
        }

        string PartName(string p)
        {
            string n;
            return ResultView.DefaultPartName.TryGetValue(p, out n) ? n : p;
        }

        /// <summary>장비 던전의 파츠 (data-part).</summary>
        public void Part(string p)
        {
            ContentRules.RdSetPart(_m.Db, _save, p);
            if (_m.OnFlush != null) _m.OnFlush();
            RenderRd();
        }

        /// <summary>단계를 고름 (data-tier: 목록에 있는 단계만, 잠긴 단계는 무시).</summary>
        public void Tier(double t)
        {
            RdTierItem it = null;
            foreach (RdTierItem x in Tiers) if (x.Tier == t) it = x;
            if (it == null || it.Lock) return;
            RdTier = t;
            RenderRd();
        }

        /// <summary>소탕 (all이면 모두 소탕): 깬 가장 높은 단계의 보상.</summary>
        public void Sweep(bool all)
        {
            RdSweepResult r = ContentRules.RdSweep(_m.Db, _save, RdDungeon, all, _rand);
            if (r == null) return;
            if (_m.OnFlush != null) _m.OnFlush();
            _m.PopReward("소탕 " + r.N.ToJsString() + "번", r.Got, RenderRd);
        }

        /// <summary>HTML <c>rdStart</c>: 남은 횟수가 있고 열린 단계면 그 단계로 던전에.</summary>
        public void RdGo()
        {
            RdInfo r = ContentRules.RdInfo(_m.Db, _save, RdDungeon);
            if (JsOps.Lt(r.Left, 1) || RdTier > r.Top) return;
            if (_save.Deck.Count == 0) GameRules.DeckAuto(_db, _save);
            if (OnStart != null) OnStart(new ContentRunReq { Dungeon = RdDungeon, Tier = RdTier, Part = r.Part });
        }

        // ───── 끝없는 탑 (scr_tower, TW-1 ~ TW-10) ─────

        public void RenderTower()
        {
            TowerInfo t = ContentRules.TowerInfo(_m.Db, _save);
            StageDef st = GameRules.TowerStage(_db, t.Next);
            TowerBest = t.Best != 0 && !double.IsNaN(t.Best) ? S(t.Best) + "층까지" : "";
            W("text", "towerBest", TowerBest);
            if (st == null)
            {
                TowerNone = true;
                TowerGoOff = true;
                W("html", "towerFloor", "<span>더 오를 층이 없습니다.</span>");
                W("disabled", "towerGo", "1");
                return;
            }
            TowerNone = false;
            double myCp = GameRules.DeckCp(_db, _save);
            CpBandRow band = GameRules.CpBand(_db, myCp, st.RecCp);
            TowerFloorText = S(t.Next) + "층";
            TowerFloorSub = (st.Boss ? "보스 층" : "방 하나") + " · 구슬과 배수가 없는 판";
            W("html", "towerFloor", "<b>" + TowerFloorText + "</b><span>" + TowerFloorSub + "</span>");
            RecText = Fmt(st.RecCp);
            MyCpText = Fmt(myCp);
            BandId = band.Id;
            BandName = band.Name;
            RewardText = _m.RewardRows(ContentRules.TowerReward(_m.Db, _save, t.Next));
            W("html", "towerSel", "<p class=\"endcp\"><span>권장 <b>" + RecText + "</b></span><span>내 덱 <b>" + MyCpText + "</b> <i class=\"band " + BandId + "\">" + BandName + "</i></span></p><span>첫 클리어 보상: " + RewardText + "</span>");
            TowerGoOff = false;
            W("disabled", "towerGo", "0");
            TowerGoText = S(t.Next) + "층 도전";
            W("text", "towerGo", TowerGoText);
        }

        /// <summary>HTML <c>towerStart</c>: 다음 층에 도전.</summary>
        public void TowerGo()
        {
            TowerInfo t = ContentRules.TowerInfo(_m.Db, _save);
            if (!t.Open) return;
            if (_save.Deck.Count == 0) GameRules.DeckAuto(_db, _save);
            if (OnStart != null) OnStart(new ContentRunReq { Tower = true, Floor = t.Next });
        }

        // ───── 큰 버튼과 뒤로 ─────

        /// <summary>도전에서는 로비로, 반복 던전·탑에서는 도전으로 (HTML <c>mainAction</c>, rdBack, towerBack).</summary>
        public void Back()
        {
            if (Phase == "rd" || Phase == "tower") SetPhase("challenge");
            else SetPhase("lobby");
        }

        /// <summary>큰 버튼의 글 (HTML <c>renderMain</c>): [글, 작은 글].</summary>
        public string[] MainLabel()
        {
            return Phase == "rd" || Phase == "tower" ? new[] { "뒤로", "도전" } : new[] { "로비", "돌아가기" };
        }
    }
}
