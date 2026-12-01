using System;
using System.Collections.Generic;
using System.Text;
using PD.Core;
using PD.Core.Content;
using PD.Core.Rules;

namespace PD.Game
{
    /// <summary>로비의 지속 콘텐츠 아이콘과 빨간 점 (HTML <c>refreshCc</c>).</summary>
    public sealed class CcIcons
    {
        public string IdleText;      // 쌓인 시간 "h:mm" 또는 "가득"
        public bool IdleFull;
        public bool DotIdle;
        public bool DotMission;
        public bool DotChallenge;
        public bool DotAchieve;
    }

    /// <summary>
    /// 로비의 지속 콘텐츠: 방치 보상·미션·출석·업적(도감 팝업의 업적 탭) 팝업, 받은 보상 팝업, 아이콘의 글과 빨간 점, 날이 바뀜(출석, 지난 미션 보상, 처음 열림),
    /// 1초마다의 일(시간 쌓기, 업적의 가장 컸던 값과 쓴 골드·얻은 교환 티켓).
    /// HTML game.js의 <c>refreshCc</c>, <c>openIdle</c>, <c>openClaimPop</c>, <c>openMission</c>, <c>openAttend</c>, <c>dailyCheck</c>, <c>openCodex</c>·<c>bindCodex</c>,
    /// <c>gotRows</c>, <c>rewardRows</c>, <c>popReward</c>, <c>ccTick</c>을 옮겼다. 팝업의 글(<see cref="ContentPop.Body"/>)은 HTML과 같다.
    /// 규칙은 <see cref="ContentRules"/>. UnityEngine을 쓰지 않는다. 확인: Tests/EditMode/U5bContentLobbyTests.
    /// <para>
    /// 잭팟 타임(U5-d2): 로비의 띠와 선물, 핀볼의 띠(<c>renderJackpot</c>), 시간대마다 한 번의 시작 연출(<c>jackpotFxCheck</c>), 띠 누르기(<c>bindJackpot</c>).
    /// 연속 진행의 최고(ach_auto_run)와 배수 최대(ach_mult_max)는 던전이 센다 (U5-d).
    /// </para>
    /// </summary>
    public sealed class ContentLobby
    {
        public readonly ContentDb Db;
        public readonly SaveState Save;
        readonly IRandom _rand;
        readonly Func<double> _now;
        readonly Dictionary<string, string> _partName;

        /// <summary>팝업을 보인다 (있던 것을 바꾼다).</summary>
        public Action<ContentPop> OnPop;
        /// <summary>팝업을 닫는다.</summary>
        public Action OnClose;
        public Action<string> OnToast;
        /// <summary>지금 저장 (HTML <c>flushSave</c>).</summary>
        public Action OnFlush;
        /// <summary>1초 안에 저장 (HTML <c>touchSave</c>).</summary>
        public Action OnTouchSave;
        /// <summary>미션의 "가기": lobby, pinball, chars, challenge, tower, gacha, inv.</summary>
        public Action<string> OnGo;
        /// <summary>아이콘의 글과 빨간 점을 고친다.</summary>
        public Action<CcIcons> OnIcons;
        /// <summary>잭팟 띠(로비의 #jpBand와 핀볼의 #jpStrip)가 바뀌었을 때 (HTML renderJackpot의 jpShown이 바뀐 때만).</summary>
        public Action<JpBandView> OnBand;
        /// <summary>잭팟 타임의 시작 연출 (mode: full, band). 끝나면 done을 부른다 (HTML jpFx의 Promise).</summary>
        public Action<string, Action> OnJackpotFx;
        /// <summary>HTML <c>phase</c> 가운데 잭팟이 보는 것: lobby, pinball, 그 밖. 핀볼이면 <see cref="BallsInPlay"/>(판에 구슬이 있다).</summary>
        public string Phase = "lobby";
        public bool BallsInPlay;

        public bool PopOpen;
        public string MsTab = "daily";
        public string CodexTab = "ach";
        public string AchGroup = "prog";
        double _ccChecked = -2;
        List<MissionTierItem> _msTiers = new List<MissionTierItem>();
        double _ccTickAt;                                   // HTML의 ccTickAt = 0 (프레임 시각은 0부터)
        string _jpShown = "";
        double _lastGold = double.NaN, _lastXt = double.NaN;
        /// <summary>HTML ccTick의 <c>chain.cleared.length</c>: 연속 진행에서 깬 스테이지 수 (chain이 없으면 NaN). 게임이 잇는다 (U5-d3).</summary>
        public Func<double> ChainCleared;
        /// <summary>HTML ccTick의 던전 갈래 (<c>phase === 'dungeon' &amp;&amp; run</c>: 배수가 최대에 닿음 ach_mult_max). 게임이 잇는다 (U5-d3).</summary>
        public Action DungeonTick;

        static readonly Dictionary<string, string> CurName = new Dictionary<string, string> { { "gold", "골드" }, { "exp", "경험치" }, { "ball", "구슬" }, { "ticket", "뽑기권" } };
        static readonly Dictionary<string, string> MsGo = new Dictionary<string, string>
        {
            { "dungeon_run", "lobby" }, { "ball_shot", "pinball" }, { "enh", "chars" }, { "rd_run", "challenge" }, { "tower_floor", "tower" }, { "gacha", "gacha" }, { "box_open", "inv" },
        };

        /// <summary>미션의 종류마다 "가기"가 가는 화면 (HTML <c>MS_GO</c>). 없으면 null (가기 버튼이 없다).</summary>
        public static string GoOf(string type)
        {
            string go;
            return type != null && MsGo.TryGetValue(type, out go) ? go : null;
        }

        /// <summary>HTML <c>MS_GO</c>의 열쇠 (테스트가 HTML의 표와 견준다).</summary>
        public static IEnumerable<string> GoTypes
        {
            get { return MsGo.Keys; }
        }
        static readonly string[][] AchGroups = { new[] { "prog", "진행" }, new[] { "collect", "수집" }, new[] { "grow", "성장" }, new[] { "pinball", "핀볼" } };
        /// <summary>시간이 쌓이는 화면 (IR-1. HTML <c>NOBATTLE</c>: 정산·던전·핀볼은 아니다).</summary>
        public static readonly string[] NoBattle = { "lobby", "deck", "chars", "detail", "gacha", "gres", "inv", "challenge", "rd", "tower" };

        public ContentLobby(ContentDb db, SaveState save, IRandom rand, Func<double> now, Dictionary<string, string> partName = null)
        {
            Db = db;
            Save = save;
            _rand = rand;
            _now = now;
            _partName = partName ?? ResultView.DefaultPartName;
        }

        double Now()
        {
            return _now();
        }

        // ───── 도움 ─────

        static string S(double x)
        {
            return JsNum.ToString(x);
        }

        static string Fmt(double v)
        {
            return GameRules.FmtNum(v);
        }

        /// <summary>HTML <c>esc</c>: &amp; &lt; &gt; "</summary>
        public static string Esc(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    default: sb.Append(ch); break;
                }
            }
            return sb.ToString();
        }

        /// <summary>HTML <c>hms</c>: 초 → "h:mm".</summary>
        public static string Hms(double sec)
        {
            sec = Math.Floor(sec);
            double h = Math.Floor(sec / 3600), m = Math.Floor(sec % 3600 / 60);
            return S(h) + ":" + (m < 10 ? "0" : "") + S(m);
        }

        static string Ico(string kind)
        {
            return "<canvas class=\"ico\" data-ico=\"" + kind + "\" width=\"48\" height=\"48\" aria-hidden=\"true\"></canvas>";
        }

        string PartName(string part)
        {
            string n;
            return _partName.TryGetValue(part, out n) ? n : "undefined";
        }

        static string CurNameOf(string id)
        {
            string n;
            return id != null && CurName.TryGetValue(id, out n) ? n : "undefined";
        }

        void Flush()
        {
            if (OnFlush != null) OnFlush();
        }

        void Toast(string t)
        {
            if (OnToast != null) OnToast(t);
        }

        void OpenPop(ContentPop p)
        {
            PopOpen = true;
            if (OnPop != null) OnPop(p);
        }

        /// <summary>HTML <c>closePop</c>.</summary>
        public void ClosePop()
        {
            PopOpen = false;
            if (OnClose != null) OnClose();
        }

        /// <summary>팝업의 버튼을 누름: 닫고 그 일을 한다 (HTML openPop의 버튼).</summary>
        public void Click(ContentPopButton b)
        {
            if (b == null || b.Disabled) return;
            ClosePop();
            if (b.Fn != null) b.Fn();
        }

        // ───── 보상 줄 ─────

        /// <summary>HTML <c>gotRows</c>: 받은 것 (구슬·골드·경험치·뽑기권, 상자 넷). ico: 아이콘의 글 (HTML <c>icoHtml</c>. null이면 로비의 캔버스 글).</summary>
        public void GotRows(JsDict<double> got, ContentPop p, StringBuilder html, Func<string, string> ico = null)
        {
            Func<string, string> icon = ico ?? Ico;
            var rows = new List<string>();
            foreach (string k in new[] { "ball", "gold", "exp", "ticket" })
            {
                if (!(got.Get(k, double.NaN) > 0)) continue;
                rows.Add("<li>" + icon(k) + " " + CurName[k] + "<b>" + Fmt(got[k]) + "</b></li>");
                p.Rows.Add(new PopRewardRow { Ico = k, Name = CurName[k], Value = Fmt(got[k]) });
            }
            foreach (string b in RulesDb.BoxIds)
            {
                if (!(got.Get(b, double.NaN) > 0)) continue;
                string name = PartName(b.Substring(4)) + " 상자";
                rows.Add("<li>" + icon(b) + " " + name + "<b>" + Fmt(got[b]) + "</b></li>");
                p.Rows.Add(new PopRewardRow { Ico = b, Name = name, Value = Fmt(got[b]) });
            }
            if (rows.Count > 0) html.Append("<ul class=\"rwlist\">").Append(string.Join("", rows)).Append("</ul>");
            else
            {
                p.Line = "받은 것이 없습니다.";
                html.Append("<p class=\"popline\">받은 것이 없습니다.</p>");
            }
        }

        /// <summary>HTML <c>rewardRows</c>: 받기 전에 보이는 보상 (상자는 "장비 상자").</summary>
        public string RewardRows(List<ContentGrant> list)
        {
            var a = new List<string>();
            foreach (ContentGrant g in list)
                a.Add(g.Kind == "box" ? (g.Id == "box_rand" ? "장비 상자 " : PartName(g.Id.Substring(4)) + " 상자 ") + Fmt(g.Amount) : CurNameOf(g.Id) + " " + Fmt(g.Amount));
            return string.Join(" · ", a);
        }

        /// <summary>받은 보상 (pop_reward, CC-12). 확인을 누르면 아이콘을 고치고 after.</summary>
        public void PopReward(string title, JsDict<double> got, Action after)
        {
            Flush();
            var p = new ContentPop { Kind = "reward", Title = title };
            var html = new StringBuilder();
            GotRows(got, p, html);
            p.Body = html.ToString();
            p.Buttons.Add(new ContentPopButton { Label = "확인", Main = true, Fn = delegate { RefreshCc(); if (after != null) after(); } });
            OpenPop(p);
        }

        // ───── 아이콘과 빨간 점 ─────

        public CcIcons RefreshCc()
        {
            if (Save.Cc == null) return null;
            double now = Now();
            IdleInfo inf = ContentRules.IdleInfo(Db, Save, now);
            ContentDots d = ContentRules.Dots(Db, Save, now);
            var ic = new CcIcons
            {
                IdleText = inf.Full ? "가득" : Hms(inf.Sec), IdleFull = inf.Full, DotIdle = d.Idle, DotMission = d.Mission, DotChallenge = d.Challenge, DotAchieve = d.Achieve,
            };
            if (OnIcons != null) OnIcons(ic);
            RenderJackpot(now);
            return ic;
        }

        // ───── 방치 보상 (pop_idle, IR-8 ~ IR-14) ─────

        public void OpenIdle()
        {
            double now = Now();
            ContentRules.Touch(Db, Save, now, true);
            IdleInfo inf = ContentRules.IdleInfo(Db, Save, now);
            IdleAmount a = inf.Amount;
            var p = new ContentPop { Kind = "idle", Title = "방치 보상" };
            p.BarPct = JsMath.Round(100 * inf.Sec / inf.Max);
            p.TimeText = Hms(inf.Sec);
            p.MaxText = " / " + Hms(inf.Max) + (inf.Full ? " · 가득" : "");
            var html = new StringBuilder();
            html.Append("<div class=\"idlebar\"><i style=\"width:").Append(S(p.BarPct)).Append("%\"></i></div>");
            html.Append("<p class=\"popline\"><b>").Append(p.TimeText).Append("</b>").Append(p.MaxText).Append("</p>");
            if (inf.HasStage)
            {
                p.Rows.Add(new PopRewardRow { Ico = "ball", Name = "구슬", Value = Fmt(a.Ball) });
                p.Rows.Add(new PopRewardRow { Ico = "gold", Name = "골드", Value = Fmt(a.Gold) });
                p.Rows.Add(new PopRewardRow { Ico = "exp", Name = "경험치", Value = Fmt(a.Exp) });
                p.Note = a.Label + " 기준";
                html.Append("<ul class=\"rwlist\"><li>").Append(Ico("ball")).Append(" 구슬<b>").Append(Fmt(a.Ball)).Append("</b></li><li>").Append(Ico("gold")).Append(" 골드<b>").Append(Fmt(a.Gold))
                    .Append("</b></li><li>").Append(Ico("exp")).Append(" 경험치<b>").Append(Fmt(a.Exp)).Append("</b></li></ul><p class=\"popnote\">").Append(p.Note).Append("</p>");
            }
            else
            {
                p.Line = "1-1을 깨면 보상이 쌓입니다.";
                html.Append("<p class=\"popline\">1-1을 깨면 보상이 쌓입니다.</p>");
            }
            p.Body = html.ToString();
            bool hasStage = inf.HasStage;
            p.Buttons.Add(new ContentPopButton
            {
                Label = inf.FastLeft > 0 ? "빠른 보상 (" + S(inf.FastLeft) + ")" : "내일 다시", Disabled = inf.FastLeft < 1 || !inf.HasStage,
                Fn = delegate
                {
                    JsDict<double> g = ContentRules.IdleFast(Db, Save, Now());
                    if (g != null) PopReward("빠른 보상", g, null);
                    else
                    {
                        Toast(hasStage ? "빠른 보상은 하루 한 번입니다." : "1-1을 깨면 받을 수 있습니다.");
                        RefreshCc();
                    }
                },
            });
            p.Buttons.Add(new ContentPopButton
            {
                Label = "받기", Main = true, Disabled = !inf.CanClaim,
                Fn = delegate
                {
                    JsDict<double> g = ContentRules.IdleClaim(Db, Save, Now());
                    if (g != null) PopReward("방치 보상", g, null);
                    else Toast("1분이 지나면 받을 수 있습니다.");
                },
            });
            OpenPop(p);
        }

        /// <summary>HTML <c>openClaimPop</c>: 아래 왼쪽 "닫기", 오른쪽 "모두 받기"(받을 것이 없으면 꺼짐), 목록만 스크롤.</summary>
        void OpenClaimPop(ContentPop p, Action claimAll, bool canClaim)
        {
            p.Buttons.Add(new ContentPopButton { Label = "닫기" });
            p.Buttons.Add(new ContentPopButton { Label = "모두 받기", Main = true, Fn = claimAll, Disabled = claimAll == null || !canClaim });
            p.ClaimList = true;
            OpenPop(p);
        }

        // ───── 미션 (pop_mission, MS-6 ~ MS-9) ─────

        public void OpenMission()
        {
            MissionView v = ContentRules.MissionView(Db, Save);
            bool daily = MsTab == "daily";
            List<MissionItem> list = daily ? v.Daily : v.Weekly;
            List<MissionTierItem> tiers = daily ? v.TierD : v.TierW;
            double pt = daily ? v.PointD : v.PointW;
            _msTiers = tiers;
            var p = new ContentPop { Kind = "mission", Title = "미션" };
            var html = new StringBuilder();
            p.Tabs.Add(new PopTab { Key = "daily", Label = "일일", On = daily, Dot = v.DotD });
            p.Tabs.Add(new PopTab { Key = "weekly", Label = "주간", On = !daily, Dot = v.DotW });
            html.Append("<div class=\"mstabs\"><button type=\"button\" data-tab=\"daily\" class=\"").Append(daily ? "on" : "").Append("\">일일").Append(v.DotD ? "<i class=\"dot\"></i>" : "")
                .Append("</button><button type=\"button\" data-tab=\"weekly\" class=\"").Append(!daily ? "on" : "").Append("\">주간").Append(v.DotW ? "<i class=\"dot\"></i>" : "").Append("</button></div>");
            p.Note = "활동 포인트 " + S(pt) + " / " + S(v.MaxPt) + " · " + (daily ? "내일 " : "") + "오전 5시에 바뀝니다";
            html.Append("<p class=\"popnote\">").Append(p.Note).Append("</p>");
            p.TierBarPct = JsMath.Round(100 * pt / v.MaxPt);
            html.Append("<div class=\"mstier\"><div class=\"bar\"><i style=\"width:").Append(S(p.TierBarPct)).Append("%\"></i></div>");
            for (int i = 0; i < tiers.Count; i++)
            {
                MissionTierItem t = tiers[i];
                var x = new PopTier
                {
                    Pt = t.Pt, Cls = (t.Claimed ? "got" : t.Open ? "open" : "") + (i == tiers.Count - 1 ? " big" : ""), LeftPct = 100 * t.Pt / v.MaxPt, Title = RewardRows(t.Reward),
                    Mark = t.Claimed ? "✓" : "▣",
                };
                p.Tiers.Add(x);
                html.Append("<button type=\"button\" data-tier=\"").Append(S(t.Pt)).Append("\" class=\"").Append(x.Cls).Append("\" style=\"left:").Append(S(x.LeftPct)).Append("%\" title=\"")
                    .Append(x.Title).Append("\"><span class=\"bx\">").Append(x.Mark).Append("</span>").Append(S(t.Pt)).Append("</button>");
            }
            html.Append("</div><ul class=\"mslist\">");
            foreach (MissionItem m in list)
            {
                var r = new PopListRow { Name = m.Name, Small = Fmt(m.Prog.ToNumber()) + " / " + Fmt(m.N) + " · " + S(m.Point) + "점" };
                string btn;
                string go;
                if (m.Claimed)
                {
                    r.Btn = "done";
                    r.BtnText = "완료";
                    btn = "<button type=\"button\" class=\"mini\" disabled>완료</button>";
                }
                else if (m.Done)
                {
                    r.Btn = "claim";
                    r.BtnText = "받기";
                    r.Arg = m.Id;
                    btn = "<button type=\"button\" class=\"mini done\" data-claim=\"" + m.Id + "\">받기</button>";
                }
                else if (m.Type != null && MsGo.TryGetValue(m.Type, out go))
                {
                    r.Btn = "go";
                    r.BtnText = "가기";
                    r.Arg = go;
                    btn = "<button type=\"button\" class=\"mini\" data-go2=\"" + go + "\">가기</button>";
                }
                else
                {
                    r.Btn = "none";
                    btn = "<span></span>";
                }
                p.List.Add(r);
                html.Append("<li><span>").Append(Esc(m.Name)).Append("<small>").Append(r.Small).Append("</small></span>").Append(btn).Append("</li>");
            }
            html.Append("</ul>");
            p.Body = html.ToString();
            bool can = false;
            foreach (MissionItem m in list) if (m.Done && !m.Claimed) can = true;
            foreach (MissionTierItem t in tiers) if (t.Open && !t.Claimed) can = true;
            OpenClaimPop(p, MissionClaimAll, can);
        }

        void MissionClaimAll()
        {
            MissionClaimAllResult r = ContentRules.MissionClaimAll(Db, Save, MsTab, _rand);
            Flush();
            if (r.Got.Count > 0) PopReward("미션 보상", r.Got, OpenMission);
            else
            {
                if (!(r.Points != 0)) Toast("받을 것이 없습니다.");
                OpenMission();
            }
        }

        /// <summary>미션 팝업의 탭 (data-tab).</summary>
        public void MissionTab(string tab)
        {
            MsTab = tab;
            OpenMission();
        }

        /// <summary>미션의 "받기" (data-claim).</summary>
        public void MissionClaim(string id)
        {
            ContentRules.MissionClaim(Db, Save, id);
            Flush();
            OpenMission();
        }

        /// <summary>단계 상자 (data-tier): 열렸으면 받고, 아니면 그 보상을 알린다.</summary>
        public void MissionTier(double pt)
        {
            JsDict<double> g = ContentRules.TierClaim(Db, Save, MsTab, pt, _rand);
            if (g != null)
            {
                ClosePop();
                PopReward("단계 상자", g, OpenMission);
                return;
            }
            MissionTierItem t = null;
            foreach (MissionTierItem x in _msTiers) if (x.Pt == pt) { t = x; break; }
            Toast(RewardRows(t != null ? t.Reward : new List<ContentGrant>()));
        }

        /// <summary>미션의 "가기" (data-go2).</summary>
        public void MissionGo(string go)
        {
            ClosePop();
            if (OnGo != null) OnGo(go);
        }

        // ───── 출석 (pop_attend, AT-1 ~ AT-6) ─────

        public void OpenAttend(Action after)
        {
            AttendView v = ContentRules.AttendView(Db, Save);
            JsNode cc = ContentRules.Cc(Db, Save);
            double dk = ContentRules.DayKey(Db, JsMath.Max(Now(), cc.Get("last_seen_ts").ToNumber()));
            bool taken = JsOps.Is(cc.Get("attend_day_key"), dk);
            double today = taken ? (v.Idx == 1 ? 7 : v.Idx - 1) : v.Idx;
            var p = new ContentPop { Kind = "attend", Title = "출석", Sticky = !taken };
            var html = new StringBuilder("<div class=\"atgrid\">");
            foreach (AttendDay r in v.Rows)
            {
                var c = new PopAttendCell
                {
                    Day = r.Day, Cls = (r.Day == 7 ? "d7 " : "") + (r.Day < today || (taken && r.Day == today) ? "got" : r.Day == today ? "today" : ""), Reward = RewardRows(r.Reward),
                };
                p.Cells.Add(c);
                html.Append("<div class=\"").Append(c.Cls).Append("\"><b>").Append(S(r.Day)).Append("일째</b>").Append(c.Reward).Append("</div>");
            }
            p.Note = "한 바퀴 중 " + S(today) + "일째" + (taken ? " · 오늘은 받았습니다" : " · 아무 곳이나 누르면 받습니다");
            html.Append("</div><p class=\"popnote\">").Append(p.Note).Append("</p>");
            p.Body = html.ToString();
            p.Buttons.Add(new ContentPopButton
            {
                Label = taken ? "닫기" : "받기", Main = true,
                Fn = delegate
                {
                    if (taken)
                    {
                        if (after != null) after();
                        return;
                    }
                    AttendClaimResult r = ContentRules.AttendClaim(Db, Save, Now(), _rand);
                    Flush();
                    if (r != null) PopReward(S(r.Day) + "일째 출석", r.Got, after);
                    else if (after != null) after();
                },
            });
            OpenPop(p);
        }

        // ───── 날이 바뀜 (CC-14, CC-15): 켰을 때와, 던전·핀볼·팝업이 없는 로비로 돌아왔을 때 ─────

        /// <summary>HTML <c>dailyCheck</c>. lobby: 로비 화면에 있고 다른 팝업이 없다 (HTML <c>phase === 'lobby'</c>, <c>!popOpen</c>, <c>!gate</c>).</summary>
        public void DailyCheck(bool lobby)
        {
            if (Save.Cc == null || PopOpen || !lobby) return;
            double now = Now();
            JsNode cc = Save.Cc;
            double dk = ContentRules.DayKey(Db, JsMath.Max(now, cc.Get("last_seen_ts").ToNumber()));
            if (_ccChecked == dk && JsOps.Is(cc.Get("ms").Get("day_key"), dk)) return;
            _ccChecked = dk;
            TickResult res = ContentRules.Tick(Db, Save, now);
            Flush();
            Action pending = delegate
            {
                if (Save.Cc.Get("ms").Get("pending").Items.Count > 0) PopReward("지난 미션 보상", ContentRules.TakePending(Db, Save, _rand), JackpotCheck);
                else
                {
                    RefreshCc();
                    JackpotCheck();
                }
            };
            if (res.Attend) OpenAttend(pending);
            else pending();
            List<string> opened = ContentRules.NewlyOpened(Db, Save);
            if (opened.Count > 0)
            {
                Flush();
                Toast((opened.IndexOf("tower") >= 0 ? "끝없는 탑" : "골드 던전과 장비 던전") + "이 열렸습니다. \"도전\"에서 들어갑니다.");   // CC-7
            }
            RefreshCc();
        }

        void JackpotCheck()
        {
            JackpotFxCheck();
        }

        // ───── 도감과 업적 (scr_codex, AC-3 ~ AC-9) ─────

        public void OpenCodex()
        {
            List<AchItem> all = ContentRules.AchView(Db, Save);
            bool isCodex = CodexTab == "codex";
            bool anyCan = false;
            foreach (AchItem a in all) if (a.Can) anyCan = true;
            var p = new ContentPop { Kind = "codex" };
            p.Tabs.Add(new PopTab { Key = "codex", Label = "도감", On = isCodex });
            p.Tabs.Add(new PopTab { Key = "ach", Label = "업적", On = !isCodex, Dot = anyCan });
            var html = new StringBuilder();
            html.Append("<div class=\"mstabs\"><button type=\"button\" data-ctab=\"codex\" class=\"").Append(isCodex ? "on" : "").Append("\">도감</button>")
                .Append("<button type=\"button\" data-ctab=\"ach\" class=\"").Append(isCodex ? "" : "on").Append("\">업적").Append(anyCan ? "<i class=\"dot\"></i>" : "").Append("</button></div>");
            if (isCodex)
            {
                p.Title = "도감";
                p.Line = "도감은 명세(시스템·콘텐츠 12/1)가 오면 들어갑니다.";
                html.Append("<p class=\"note\">").Append(p.Line).Append("</p>");
                p.Body = html.ToString();
                OpenClaimPop(p, null, false);
                return;
            }
            p.Title = "업적";
            var list = new List<AchItem>();
            foreach (AchItem a in all) if (a.Group == AchGroup) list.Add(a);
            html.Append("<div class=\"achgroups\">");
            foreach (string[] g in AchGroups)
            {
                bool dot = false;
                foreach (AchItem a in all) if (a.Group == g[0] && a.Can) dot = true;
                p.Groups.Add(new PopTab { Key = g[0], Label = g[1], On = g[0] == AchGroup, Dot = dot });
                html.Append("<button type=\"button\" data-ag=\"").Append(g[0]).Append("\" class=\"").Append(g[0] == AchGroup ? "on" : "").Append("\">").Append(g[1]).Append(dot ? "<i class=\"dot\"></i>" : "").Append("</button>");
            }
            html.Append("</div><ul class=\"achlist\">");
            bool can = false;
            foreach (AchItem a in list)
            {
                double value = a.Value.ToNumber();
                double pct = a.Done ? 100 : JsMath.Min(100, JsMath.Round(100 * value / JsMath.Max(1, a.Goal)));
                var r = new PopListRow { Name = a.Name, BarPct = pct };
                string btn;
                if (a.Done)
                {
                    r.Btn = "done";
                    r.BtnText = "완료";
                    btn = "<button type=\"button\" class=\"mini\" disabled>완료</button>";
                }
                else if (a.Can)
                {
                    r.Btn = "claim";
                    r.BtnText = "받기";
                    r.Arg = a.Id;
                    btn = "<button type=\"button\" class=\"mini done\" data-ach=\"" + a.Id + "\">받기</button>";
                }
                else
                {
                    r.Btn = "step";
                    r.BtnText = S(a.Next) + "단계";
                    btn = "<span class=\"mini\" aria-hidden=\"true\" style=\"opacity:.5\">" + r.BtnText + "</span>";
                }
                r.Small = a.Done ? "모두 받음"
                    : S(a.Next) + "단계" + (a.Endless && a.Next > a.Total ? " (끝없음)" : "") + " · " + Fmt(JsMath.Min(value, a.Goal)) + " / " + Fmt(a.Goal) + " · " + RewardRows(a.Reward);
                p.List.Add(r);
                if (a.Can) can = true;
                html.Append("<li><span><b>").Append(Esc(a.Name)).Append("</b><small>").Append(r.Small).Append("</small><span class=\"bar\"><i style=\"width:").Append(S(pct)).Append("%\"></i></span></span>")
                    .Append(btn).Append("</li>");
            }
            html.Append("</ul>");
            p.Body = html.ToString();
            OpenClaimPop(p, AchClaimGroup, can);
        }

        void AchClaimGroup()
        {
            JsDict<double> got = ContentRules.AchClaimGroup(Db, Save, AchGroup, _rand);
            if (got != null) PopReward("업적 보상", got, OpenCodex);
            else
            {
                Toast("받을 것이 없습니다.");
                OpenCodex();
            }
        }

        /// <summary>도감 팝업의 탭 (data-ctab).</summary>
        public void CodexTabClick(string tab)
        {
            CodexTab = tab;
            OpenCodex();
        }

        /// <summary>업적의 묶음 (data-ag).</summary>
        public void AchGroupClick(string group)
        {
            AchGroup = group;
            OpenCodex();
        }

        /// <summary>업적의 "받기" (data-ach): 한 단계.</summary>
        public void AchClaim(string id)
        {
            JsDict<double> got = ContentRules.AchClaim(Db, Save, id, false, _rand);
            if (got != null) PopReward("업적 보상", got, OpenCodex);
        }

        // ───── 잭팟 타임 (System/10 7.1, 16차 1.7): 로비의 띠와 선물, 핀볼의 띠, 시작 연출 ─────

        /// <summary>HTML <c>mmss</c>: 초 → "mm:ss".</summary>
        public static string Mmss(double sec)
        {
            sec = JsMath.Max(0, Math.Floor(sec));
            double m = Math.Floor(sec / 60), x = sec % 60;
            return (m < 10 ? "0" : "") + S(m) + ":" + (x < 10 ? "0" : "") + S(x);
        }

        /// <summary>HTML <c>mtxt</c>: 소수 한 자리.</summary>
        public static string Mtxt(double v)
        {
            return S(JsMath.Round(v * 10) / 10);
        }

        /// <summary>HTML <c>renderJackpot(now)</c>: 띠의 글이 바뀌었을 때만 <see cref="OnBand"/>. now가 NaN이면 지금.</summary>
        public JpBandView RenderJackpot(double now = double.NaN)
        {
            if (Save.Cc == null) return null;
            double t = double.IsNaN(now) || now == 0 ? Now() : now;
            bool open = ContentRules.Unlocked(Db, Save, "jackpot");
            JackpotState st = open ? ContentRules.JackpotState(Db, Save, t) : new JackpotState();
            JackpotGiftInfo g = st.On ? ContentRules.JackpotGiftInfo(Db, Save, t) : null;
            string txt = st.On ? "잭팟 타임" : st.Soon ? "곧 잭팟 타임" : "", sub = st.On ? "남은 " + Mmss(st.Left) : st.Soon ? Mmss(st.Left) : "";
            string key = txt + "|" + sub + "|" + (g != null ? (g.Taken ? "t" : S(g.Ball)) : "");
            if (key == _jpShown) return null;
            _jpShown = key;
            var v = new JpBandView
            {
                Hidden = txt.Length == 0, On = st.On, Txt = txt, Sub = sub, Gift = g != null && !g.Taken, StripHidden = !st.On,
                StripText = st.On ? "잭팟 타임 · 골드·경험치 ×" + Mtxt(st.Mult) + " · 남은 " + Mmss(st.Left) : "",
            };
            v.SubHtml = Esc(sub) + (v.Gift ? " <i class=\"gift\">선물 받기</i>" : "");
            if (OnBand != null) OnBand(v);
            return v;
        }

        /// <summary>띠를 새로 그린 화면이 처음 그릴 때 (유니티는 장면마다 띠를 새로 만든다. HTML은 띠가 늘 있다).</summary>
        public void ForceBand()
        {
            _jpShown = "";
            RenderJackpot();
        }

        /// <summary>HTML <c>jackpotFxCheck</c>: 시간대마다 한 번, 로비나 핀볼에 있고 팝업이 없을 때 시작 연출 (JT-6. 출석과 지난 보상 다음).</summary>
        public void JackpotFxCheck()
        {
            if (Save.Cc == null || PopOpen || (Phase != "lobby" && Phase != "pinball") || !ContentRules.Unlocked(Db, Save, "jackpot")) return;
            string key = ContentRules.JackpotFxDue(Db, Save, Now());
            if (key == null) return;
            ContentRules.JackpotFxSeen(Db, Save, key);
            Flush();
            RenderJackpot(Now());
            JpFx(Phase == "pinball" && BallsInPlay ? "band" : "full", null);
        }

        void JpFx(string mode, Action done)
        {
            if (OnJackpotFx != null) OnJackpotFx(mode, done ?? delegate { });
            else if (done != null) done();
        }

        /// <summary>
        /// 로비의 잭팟 띠를 누름 (HTML bindJackpot): 이 시간대의 선물을 받지 않았으면 받고 띠의 연출 뒤 "잭팟 선물",
        /// 아니고 잭팟 타임이면 핀볼로 (<see cref="OnGo"/>("pinball")).
        /// </summary>
        public void BandTap()
        {
            JackpotGiftInfo g = ContentRules.JackpotGiftInfo(Db, Save, Now());
            if (g != null && !g.Taken)
            {
                JsDict<double> got = ContentRules.JackpotGift(Db, Save, Now());
                Flush();
                _jpShown = "";
                RenderJackpot();
                JpFx("band", delegate { PopReward("잭팟 선물", got ?? new JsDict<double>(), null); });
                return;
            }
            if (ContentRules.JackpotState(Db, Save, Now()).On && OnGo != null) OnGo("pinball");
        }

        // ───── 켤 때와 1초마다 ─────

        /// <summary>켤 때 (HTML 끝의 boot): 저장의 모양을 맞추고 끈 동안의 시간을 더한다 (IR-2. 시각을 되돌렸으면 쌓이지 않는다, CC-2).</summary>
        public void Boot()
        {
            ContentRules.Norm(Db, Save, Now());
            ContentRules.Touch(Db, Save, Now(), true);
        }

        /// <summary>
        /// HTML <c>ccTick(now)</c>의 화면과 상관없는 몫: 1초에 한 번, 시간을 쌓고(IR-2, 시간이 쌓이는 화면에서만), 업적의 가장 컸던 값(가진 구슬, 덱 전투력)과
        /// 쓴 골드·얻은 교환 티켓을 센다. tick: HTML의 프레임 시각(밀리초), accrue: 시간이 쌓이는 화면(<see cref="NoBattle"/>). 한 일이 있으면 true.
        /// 로비면 부르는 쪽이 이어서 <see cref="RefreshCc"/>와 <see cref="DailyCheck"/>를 부른다.
        /// </summary>
        public bool CcTick(double tick, bool accrue)
        {
            if (tick - _ccTickAt < 1000) return false;
            if (Save.Cc == null) ContentRules.Norm(Db, Save, Now());
            _ccTickAt = tick;
            ContentRules.Touch(Db, Save, Now(), accrue);
            if (OnTouchSave != null) OnTouchSave();
            ContentRules.AchMax(Db, Save, "ach_ball_hold", Or0(Save.Cur.Ball));
            ContentRules.AchMax(Db, Save, "ach_deck_cp", GameRules.DeckCp(Db.Rules, Save));
            if (!double.IsNaN(_lastGold) && Save.Cur.Gold < _lastGold) ContentRules.AchAdd(Db, Save, "ach_gold_use", _lastGold - Save.Cur.Gold);
            if (!double.IsNaN(_lastXt) && Or0(Save.Cur.Xticket) > _lastXt) ContentRules.AchAdd(Db, Save, "ach_xticket", Or0(Save.Cur.Xticket) - _lastXt);
            _lastGold = Save.Cur.Gold;
            _lastXt = Or0(Save.Cur.Xticket);
            double chain = ChainCleared != null ? ChainCleared() : double.NaN;
            if (!double.IsNaN(chain)) ContentRules.AchMax(Db, Save, "ach_auto_run", chain);   // 연속 진행의 최고
            if (DungeonTick != null) DungeonTick();                                          // 배수가 최대에 닿음
            return true;
        }

        static double Or0(double x)
        {
            return x != 0 && !double.IsNaN(x) ? x : 0;
        }
    }
}
