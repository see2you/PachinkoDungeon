using System;
using System.Collections.Generic;
using System.Text;
using PD.Core;
using PD.Core.Content;
using PD.Core.Dungeon;
using PD.Core.Rules;

namespace PD.Game
{
    /// <summary>
    /// 던전 한 판의 지속 콘텐츠 몫 (U5-c2). HTML game.js의 <c>startRun(cx)</c>의 반복 던전·탑 갈래(hooks의 onClear·onEnd),
    /// <c>rdStart</c>, <c>openRdEnd</c>(pop_rd_result, RD-11), <c>towerStart</c>, <c>openTowerEnd</c>(pop_tower_result, TW-6), <c>drawContentHead</c>,
    /// 그리고 본 진행에서 세는 미션·업적(<c>Content.bump</c> dungeon_run, <c>Content.achAdd</c> ach_mon_kill·ach_roulette_max·ach_dungeon_run).
    /// <see cref="Content"/>가 없으면(U4-d의 기준 결과) 세지 않는다. 확인: Tests/Golden/u5c2_content_run.json.
    /// </summary>
    public sealed partial class DungeonSession
    {
        /// <summary>지속 콘텐츠 (HTML의 전역 <c>Content</c>와 그 표). null이면 세지 않고, 반복 던전·탑의 판도 없다.</summary>
        public ContentLobby Content;
        /// <summary>바뀐 것이 있다 (HTML <c>touchSave()</c>: 1초 안에 쓴다).</summary>
        public event Action TouchSave;
        /// <summary>반복 던전의 고른 던전과 단계 (HTML <c>rdNow</c>). 반복 던전의 결과에서 "닫기"를 누르면 이것으로 반복 던전 화면에 돌아간다 (phase rd).</summary>
        public string RdNowDungeon = "gold";
        public double RdNowTier = 1;
        /// <summary>연속 진행 토글을 감춘다 (HTML <c>$('autoBtn').hidden = true</c>: 새 콘텐츠의 전투에는 없다, CC-10).</summary>
        public bool AutoHidden;

        /// <summary>도전 화면의 출격·도전에서 온 판 (HTML rdStart·towerStart의 <c>chain = null; startRun(cx)</c>. 남은 횟수와 열림은 도전 화면이 이미 보았다).</summary>
        public void StartContent(ContentRunReq cx)
        {
            Chain = null;
            StartRun(cx);
        }

        /// <summary>HTML <c>rdStart()</c>: 남은 횟수가 있고 열린 단계면 <see cref="RdNowDungeon"/>의 <see cref="RdNowTier"/>단계로.</summary>
        public void RdStart()
        {
            if (Content == null) return;
            RdInfo r = ContentRules.RdInfo(Content.Db, _save, RdNowDungeon);
            if (JsOps.Lt(r.Left, 1) || RdNowTier > r.Top) return;
            if (_save.Deck.Count == 0) GameRules.DeckAuto(_db, _save);
            Chain = null;
            StartRun(new ContentRunReq { Dungeon = RdNowDungeon, Tier = RdNowTier, Part = r.Part });
        }

        /// <summary>HTML <c>towerStart(cutins)</c>: 늘 다음 층. 이어 오르면 캐릭터마다 쓴 컷인 수를 넘긴다 (TW-7).</summary>
        public void TowerStart(List<double> cutins)
        {
            if (Content == null) return;
            TowerInfo t = ContentRules.TowerInfo(Content.Db, _save);
            if (!t.Open) return;
            if (_save.Deck.Count == 0) GameRules.DeckAuto(_db, _save);
            Chain = null;
            StartRun(new ContentRunReq { Tower = true, Floor = t.Next, Cutins = cutins });
        }

        /// <summary>HTML startRun의 <c>if (cx) $('autoBtn').hidden = true; if (cx &amp;&amp; cx.cutins) …</c> (setPhase('dungeon') 뒤).</summary>
        void ContentRunStarted(ContentRunReq cx)
        {
            AutoHidden = true;
            Dom?.Invoke("hidden", "autoBtn", 1.0);
            if (cx.Cutins != null)
                for (int i = 0; i < Run.Heroes.Count; i++)
                {
                    double v = i < cx.Cutins.Count ? cx.Cutins[i] : double.NaN;   // cx.cutins[i] || 0
                    Run.Heroes[i].Cutins = v != 0 && !double.IsNaN(v) ? v : 0;
                }
        }

        /// <summary>hooks.onClear의 반복 던전·탑 갈래: 탑이면 그 층을 처음 깬 보상(TW-3), 반복 던전이면 횟수 하나와 보상(RD-4). 그리고 바로 저장.</summary>
        void ContentWin()
        {
            ContentRunReq q = LastRun.Content;
            JsDict<double> got = null;
            if (Content != null)
                got = q.Tower ? ContentRules.TowerWin(Content.Db, _save, q.Floor, _rand) : ContentRules.RdWin(Content.Db, _save, q.Dungeon, q.Tier, q.Part, _rand);
            LastRun.RdGot = got ?? new JsDict<double>();
            FlushSave();
        }

        /// <summary>hooks.onEnd의 반복 던전·탑 갈래: 진 판과 끝내기는 횟수를 쓰지 않는다 (RD-4). 컷인 수를 적어 둔다 (탑의 다음 층).</summary>
        void ContentEnd(string kind)
        {
            LastRun.Ended = kind;
            LastRun.Cleared = Run.Cleared;
            LastRun.BossName = null;
            var cut = new List<double>();
            foreach (HeroUnit h in Run.Heroes) cut.Add(h.Cutins);
            LastRun.Cutins = cut;
        }

        /// <summary>HTML <c>Content.achAdd(DB, save, id, n)</c>.</summary>
        void ContentAch(string id, double n)
        {
            if (Content != null) ContentRules.AchAdd(Content.Db, _save, id, n);
        }

        /// <summary>HTML <c>Content.bump(DB, save, type, n)</c>: 바뀐 것이 있으면 true.</summary>
        bool ContentBump(string type, double n)
        {
            return Content != null && ContentRules.Bump(Content.Db, _save, type, n);
        }

        DungeonRun _multRun;
        bool _multMaxSeen;

        /// <summary>
        /// HTML ccTick의 <c>if (phase === 'dungeon' &amp;&amp; run &amp;&amp; run.multRaw &amp;&amp; DCFG.mult_sum_cap &gt; 0)</c>: 더한 배수가 상한에 닿은 순간마다 ach_mult_max 하나 (U5-d3).
        /// 닿아 있는지는 판마다 (HTML run.multMaxSeen). 1초마다 <see cref="ContentLobby.CcTick"/>가 부른다.
        /// </summary>
        public void MultMaxTick()
        {
            if (Phase != "dungeon" || Run == null || !(_dcfg.MultSumCap > 0)) return;
            if (!ReferenceEquals(_multRun, Run))
            {
                _multRun = Run;
                _multMaxSeen = false;
            }
            bool at = Run.MultRaw() >= _dcfg.MultSumCap;
            if (at && !_multMaxSeen) ContentAch("ach_mult_max", 1);
            _multMaxSeen = at;
        }

        /// <summary>HTML <c>Math.max.apply(null, DCFG.roulette.segs)</c>.</summary>
        double RouletteMax()
        {
            double m = double.NegativeInfinity;
            foreach (double v in _dcfg.RouletteSegs) m = JsMath.Max(m, v);
            return m;
        }

        static string ContentIco(string kind)
        {
            return Ico(kind);
        }

        string GotRows(JsDict<double> got)
        {
            var html = new StringBuilder();
            if (Content != null) Content.GotRows(got, new ContentPop(), html, ContentIco);
            else html.Append("<p class=\"popline\">받은 것이 없습니다.</p>");
            return html.ToString();
        }

        /// <summary>HTML <c>openRdEnd()</c> (pop_rd_result, RD-11): 이기면 받은 것과 남은 횟수, "다음 단계"(남은 횟수가 있고 열렸으면). 지면 "던전 종료"와 횟수를 쓰지 않았다는 말.</summary>
        void OpenRdEnd()
        {
            ContentRunReq q = LastRun.Content;
            bool win = LastRun.Ended == "clear";
            RdInfo r = ContentRules.RdInfo(Content.Db, _save, q.Dungeon);
            Action back = delegate
            {
                Run = null;
                RdNowDungeon = q.Dungeon;
                RdNowTier = q.Tier;
                SetPhase("rd");
            };
            string left = r.Left.ToJsString(), max = N(r.Max);
            if (!win)
            {
                OpenPop("던전 종료", "<p class=\"endline\"><b>" + LastRun.Stage + " · " + N(LastRun.Cleared + 1) + "번째 방에서 멈춤</b><span>횟수를 쓰지 않았어요 · 남은 " + left + "/" + max + " 그대로</span></p>",
                    new List<PopButton> { new PopButton { Label = "닫기", Main = true, Fn = back } });
                return;
            }
            var btns = new List<PopButton> { new PopButton { Label = "닫기", Fn = back } };
            double nextTier = q.Tier + 1;
            if (JsOps.Gt(r.Left, 0) && nextTier <= r.Top)
            {
                string d = q.Dungeon;
                btns.Add(new PopButton
                {
                    Label = "다음 단계", Main = true, Fn = delegate
                    {
                        RdNowDungeon = d;
                        RdNowTier = nextTier;
                        RdStart();
                    },
                });
            }
            else btns[0].Main = true;
            OpenPop(N(q.Tier) + "단계 클리어", GotRows(LastRun.RdGot ?? new JsDict<double>()) + "<p class=\"popnote\">남은 횟수 " + left + "/" + max + (r.Left.Truthy() ? "" : " · 내일 오전 5시에 다시 찹니다") + "</p>", btns);
        }

        /// <summary>HTML <c>openTowerEnd()</c> (pop_tower_result, TW-6): 깨면 보상과 "닫기" · "다음 층", 지면 "던전 종료" 뒤 탑 화면.</summary>
        void OpenTowerEnd()
        {
            ContentRunReq q = LastRun.Content;
            bool win = LastRun.Ended == "clear";
            Action back = delegate
            {
                Run = null;
                SetPhase("tower");
            };
            if (!win)
            {
                OpenPop("던전 종료", "<p class=\"endline\"><b>탑 " + N(q.Floor) + "층에서 멈춤</b><span>다시 도전할 수 있어요</span></p>",
                    new List<PopButton> { new PopButton { Label = "닫기", Main = true, Fn = back } });
                return;
            }
            List<double> cut = LastRun.Cutins;
            OpenPop(N(q.Floor) + "층 클리어", GotRows(LastRun.RdGot ?? new JsDict<double>()), new List<PopButton>
            {
                new PopButton { Label = "닫기", Fn = back },
                new PopButton { Label = "다음 층", Main = true, Fn = delegate { TowerStart(cut); } },
            });
        }

        /// <summary>HTML <c>drawContentHead()</c>: 반복 던전·탑은 구슬 수와 슬롯 게이지 대신 던전 이름과 단계 (10 RD-8, 10장).</summary>
        void DrawContentHead()
        {
            DText(StageNow.Label, DW / 2, CounterY + 22, 34, Cream, 7);
            DText("구슬과 배수가 없는 던전입니다", DW / 2, 190, 13, Dim, 0, FontBody);
        }
    }
}
