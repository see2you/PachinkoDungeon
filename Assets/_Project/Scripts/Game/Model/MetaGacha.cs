using System.Collections.Generic;
using PD.Core;
using PD.Core.Rules;
using PD.Data;

namespace PD.Game
{
    /// <summary>뽑기 버튼 둘 (HTML <c>renderDrawControls</c>): 1회, 가진 만큼 "N회 뽑기"(최대 draw_max). 뽑기권이 없거나 결과 연출 중이면 흐리다.</summary>
    public sealed class DrawControlsView
    {
        public bool OneDisabled, ManyDisabled;
        /// <summary>"n회 뽑기".</summary>
        public string ManyText;
        /// <summary>버튼 안에 드는 뽑기권 수.</summary>
        public string ManyCost;

        public static DrawControlsView From(MetaSession ms)
        {
            SaveState save = ms.Game.Save;
            double t = save.Cur.Ticket, n = GameRules.DrawCount(ms.Game.Db, save);
            string k = JsNum.ToString(n >= 1 ? n : ms.Game.Db.DrawMax);
            return new DrawControlsView { OneDisabled = ms.GachaBusy || t < 1, ManyDisabled = ms.GachaBusy || n < 1, ManyText = k + "회 뽑기", ManyCost = k };
        }
    }

    /// <summary>나오는 캐릭터의 한 줄 (등급마다).</summary>
    public sealed class PoolRowView
    {
        public double Grade;
        public string GradeName, GradeColor;
        public List<PoolCharView> Chars = new List<PoolCharView>();
    }

    public sealed class PoolCharView
    {
        public string Id, Name;
        /// <summary>아직 못 가진 캐릭터 (흐리게).</summary>
        public bool NotYet;
        public GCardView Card;
    }

    /// <summary>
    /// 뽑기 (HTML <c>renderGacha</c>, scr_gacha): 뽑기권과 교환 티켓, 확률 보기, 뽑기권이 없을 때의 한 줄, 나오는 캐릭터(등급마다, 못 가진 것은 흐리게), 아래 뽑기 버튼 둘.
    /// </summary>
    public sealed class GachaView
    {
        public string Ticket, Xticket;
        public string Msg;
        public DrawControlsView Draw;
        public List<PoolRowView> Pool = new List<PoolRowView>();

        public const string NoTicketMsg = "뽑기권이 없습니다. 핀볼의 고리에 넣어 전광판에서 777을 맞히거나, 스테이지를 처음 깨면 얻습니다.";

        public static GachaView From(MetaSession ms)
        {
            GameSession s = ms.Game;
            SaveState save = s.Save;
            double t = save.Cur.Ticket;
            var v = new GachaView { Ticket = GameRules.FmtNum(t), Xticket = GameRules.FmtNum(save.Cur.Xticket), Draw = DrawControlsView.From(ms), Msg = t < 1 ? NoTicketMsg : "" };
            foreach (RateTableRow r in GameRules.RateTable(s.Db))
            {
                if (r.Chars.Count == 0) continue;
                GradeLook g = ms.Cfg.GradeOf(r.Grade);
                var row = new PoolRowView { Grade = r.Grade, GradeName = g != null ? g.Name : "undefined", GradeColor = g != null ? g.Color : null };
                foreach (RateChar c in r.Chars)
                    row.Chars.Add(new PoolCharView { Id = c.Id, Name = c.Name, NotYet = !save.Chars.ContainsKey(c.Id), Card = MetaCards.GCard(s, ms.Cfg, c.Id, "s", 0) });
                v.Pool.Add(row);
            }
            return v;
        }
    }

    /// <summary>뽑기 결과의 카드 하나.</summary>
    public sealed class GresCardView
    {
        public string Id;
        /// <summary>new, dupe, max.</summary>
        public string Kind;
        public string GradeColor;
        public GCardView Card;
        public string Name;
        /// <summary>"새로 얻음" | "중복 +1 · 지금 n개" | "최대 강화 · 교환 티켓 +n".</summary>
        public string Tag;
    }

    /// <summary>뽑기 결과 (HTML <c>renderGres</c>, scr_gacha_result): "뽑기 결과 n회", 가장 높은 등급의 색, 뽑은 차례대로 카드(5열), [덱 편성으로].</summary>
    public sealed class GresView
    {
        public string Title;
        public string TopColor;
        public List<GresCardView> Cards = new List<GresCardView>();
        public DrawControlsView Draw;

        public static GresView From(MetaSession ms)
        {
            GameSession s = ms.Game;
            List<GrantResult> list = ms.LastDraw ?? new List<GrantResult>();
            double top = 0;
            foreach (GrantResult x in list) top = System.Math.Max(top, x.Grade);
            GradeLook tg = ms.Cfg.GradeOf(top) ?? ms.Cfg.GradeOf(1);
            var v = new GresView { Title = "뽑기 결과 " + list.Count + "회", TopColor = tg != null ? tg.Color : null, Draw = DrawControlsView.From(ms) };
            foreach (GrantResult x in list)
            {
                CharRow c = s.Db.CharOf[x.Id];
                GradeLook g = ms.Cfg.GradeOf(x.Grade);
                string tag = x.Kind == "new" ? "새로 얻음" : x.Kind == "dupe" ? "중복 +1 · 지금 " + JsNum.ToString(x.DupeCnt) + "개" : "최대 강화 · 교환 티켓 +" + JsNum.ToString(x.XticketCnt);
                v.Cards.Add(new GresCardView { Id = x.Id, Kind = x.Kind, GradeColor = g != null ? g.Color : null, Card = MetaCards.GCard(s, ms.Cfg, x.Id, "m"), Name = c.Name, Tag = tag });
            }
            return v;
        }
    }

    /// <summary>확률 보기의 표 한 줄.</summary>
    public sealed class MetaPopRow
    {
        public string Label, Value;
        /// <summary>등급 줄 (등급 표식과 색).</summary>
        public bool GradeRow;
        public string Color;
        /// <summary>"아직 캐릭터가 없습니다" (흐리게).</summary>
        public bool Dim;
        /// <summary>작은 글 (상자 확률의 "n종").</summary>
        public string Sub;
        /// <summary>장비 줄 (상자 결과): 파츠와 아이콘 모양. 아니면 null.</summary>
        public string Part;
        public int Shape;
    }

    public static class MetaRates
    {
        /// <summary>pct(v) = (Math.round(v * 1000) / 1000) + '%'.</summary>
        public static string Pct(double v)
        {
            return JsNum.ToString(JsMath.Round(v * 1000) / 1000) + "%";
        }

        /// <summary>확률 보기 (HTML <c>showRates</c>, pop_gacha_rate, G-9): 게임이 실제로 쓰는 표에서 바로 그린다.</summary>
        public static MetaPop Pop(MetaSession ms)
        {
            var p = new MetaPop { Kind = "rates", Title = "확률 보기" };
            p.Lines.Add("등급을 먼저 뽑고, 그 등급의 캐릭터 가운데 하나가 같은 확률로 나옵니다. 가진 캐릭터에 따라 확률이 바뀌지 않습니다.");
            p.Lines.Add("천장은 없습니다. 몇 번을 뽑아도 확률은 같습니다.");
            List<RateTableRow> rows = GameRules.RateTable(ms.Game.Db);
            var table = new System.Text.StringBuilder();
            var names = new List<string>();
            foreach (RateTableRow r in rows)
            {
                GradeLook g = ms.Cfg.GradeOf(r.Grade);
                string gn = g != null ? g.Name : "undefined";
                p.Table.Add(new MetaPopRow { Label = gn, Value = Pct(r.RatePct), GradeRow = true, Color = g != null ? g.Color : null });
                foreach (RateChar c in r.Chars) p.Table.Add(new MetaPopRow { Label = c.Name, Value = Pct(c.RatePct) });
                if (r.Chars.Count == 0) p.Table.Add(new MetaPopRow { Label = "아직 캐릭터가 없습니다", Value = "—", Dim = true });
                names.Add(r.Name + " " + JsNum.ToString(r.XticketCnt) + "장");
            }
            foreach (MetaPopRow t in p.Table) table.Append(t.Label).Append(t.Value);
            p.Lines.Add(MetaPop.TableMark);
            p.TableText = table.ToString();
            p.Lines.Add("같은 캐릭터가 나오면 중복이 되어 강화에 씁니다. 강화 99에 필요한 중복을 다 모은 캐릭터가 또 나오면 교환 티켓으로 바뀝니다: " +
                string.Join(", ", names) + ". 교환 티켓은 뽑기권과 다른 재화이고, 쓰는 곳은 아직 없습니다.");
            p.Buttons.Add(new MetaPopButton { Label = "닫기", Main = true });
            return p;
        }
    }
}
