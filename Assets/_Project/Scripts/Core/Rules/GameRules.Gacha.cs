using System;
using System.Collections.Generic;

namespace PD.Core.Rules
{
    public static partial class GameRules
    {
        // ───── 뽑기 (G-1 ~ G-11, P-1 ~ P-2, T-1 ~ T-3) ─────

        public static double GradeRate(RulesDb db, double grade)
        {
            foreach (RateRow r in db.Rate) if (r.Grade == grade) return r.RatePct;
            return 0;
        }

        /// <summary>확률 보기에 싣는 표. 게임이 실제로 쓰는 표에서 바로 만든다 (G-9).</summary>
        public static List<RateTableRow> RateTable(RulesDb db)
        {
            var outList = new List<RateTableRow>();
            foreach (GradeRow g in db.Grades)
            {
                List<CharRow> list;
                if (!db.PoolByGrade.TryGetValue(K(g.Grade), out list)) list = new List<CharRow>();
                double pct = GradeRate(db, g.Grade);
                var row = new RateTableRow { Grade = g.Grade, Name = g.Name, RatePct = pct, XticketCnt = db.XticketOf[K(g.Grade)].XticketCnt };
                foreach (CharRow c in list) row.Chars.Add(new RateChar { Id = c.Id, Name = c.Name, RatePct = list.Count > 0 ? pct / list.Count : 0 });
                outList.Add(row);
            }
            return outList;
        }

        /// <summary>G-3: 등급을 확률표로 뽑고, 그 등급 안의 캐릭터 가운데 하나를 같은 확률로 뽑는다. 난수를 두 번 쓴다.</summary>
        public static CharRow RollOne(RulesDb db, IRandom rand)
        {
            double r = rand.Next() * 100, grade = 0;
            foreach (RateRow row in db.Rate)
            {
                if (row.RatePct <= 0) continue;
                grade = row.Grade;
                r -= row.RatePct;
                if (r < 0) break;
            }
            List<CharRow> list = db.PoolByGrade[K(grade)];
            return list[(int)Min(list.Count - 1, Floor(rand.Next() * list.Count))];
        }

        public static bool IsFull(RulesDb db, OwnedChar o)
        {
            return o.Enh + o.Dupe >= db.EnhMax;
        }

        /// <summary>P-2: 뽑은 캐릭터 하나의 처리. 못 가졌으면 얻고, 가졌으면 중복이 늘고, 99강 분량을 다 모았으면 교환 티켓으로 바뀐다.</summary>
        public static GrantResult GrantChar(RulesDb db, SaveState save, string id)
        {
            CharRow c = db.CharOf[id];
            OwnedChar o;
            if (!save.Chars.TryGetValue(id, out o))
            {
                save.Chars[id] = new OwnedChar();
                save.NewChars[id] = 1;
                bool joined = DeckJoin(db, save, id);   // D-9
                return new GrantResult { Id = id, Grade = c.Grade, Kind = "new", DupeCnt = 0, XticketCnt = 0, Joined = joined };
            }
            if (!IsFull(db, o))
            {
                o.Dupe++;
                return new GrantResult { Id = id, Grade = c.Grade, Kind = "dupe", DupeCnt = o.Dupe, XticketCnt = 0, Joined = false };
            }
            double n = db.XticketOf[K(c.Grade)].XticketCnt;   // T-1
            save.Cur.Xticket += n;
            string gk = K(c.Grade);
            save.Gacha.Xconv[gk] = Or(save.Gacha.Xconv.Get(gk, double.NaN), 0) + 1;   // T-1b
            return new GrantResult { Id = id, Grade = c.Grade, Kind = "max", DupeCnt = o.Dupe, XticketCnt = n, Joined = false };
        }

        /// <summary>연속 버튼이 이번에 뽑는 횟수: 가진 뽑기권과 최대 횟수 가운데 작은 수 (G-4).</summary>
        public static double DrawCount(RulesDb db, SaveState save)
        {
            return Min(db.DrawMax, Floor(save.Cur.Ticket));
        }

        /// <summary>
        /// 뽑기 한 번(연속 포함). 버튼을 누른 순간에 결과가 전부 정해진다 (G-5). 결과는 앞에서부터 하나씩 처리한다 (G-6).
        /// 가진 캐릭터에 따라 확률을 바꾸지 않는다 (G-8). 천장은 없다.
        /// </summary>
        public static GachaResult GachaDraw(RulesDb db, SaveState save, double want, IRandom rand)
        {
            double n = Min(want, DrawCount(db, save));
            if (n <= 0) return new GachaResult { Ok = false, Reason = "no_ticket" };
            save.Cur.Ticket -= n;   // G-1: 1회에 1장
            var r = new GachaResult { Ok = true, Reason = "" };
            for (int i = 0; i < n; i++)
            {
                CharRow c = RollOne(db, rand);
                save.Gacha.DrawCnt++;
                r.Results.Add(GrantChar(db, save, c.Id));
            }
            return r;
        }

        // ───── 강화 (E-1 ~ E-9) ─────

        /// <summary>강화 단계 toEnh가 되는 데 드는 골드 (enh 표의 cost_gold_g{등급}). 표에 줄이 없으면 0.</summary>
        public static double EnhCost(RulesDb db, string id, double toEnh)
        {
            EnhRow r;
            if (!db.EnhOf.TryGetValue(K(toEnh), out r)) return 0;
            double v;
            return r.Cols.TryGetValue("cost_gold_g" + K(db.CharOf[id].Grade), out v) ? v : double.NaN;
        }

        /// <summary>지금 한 번 강화할 수 있는지와, 안 되면 이유 (not_owned, max, no_dupe, no_gold).</summary>
        public static EnhResult EnhCheck(RulesDb db, SaveState save, string id)
        {
            OwnedChar o;
            if (!save.Chars.TryGetValue(id, out o)) return new EnhResult { Ok = false, Reason = "not_owned" };
            if (o.Enh >= db.EnhMax) return new EnhResult { Ok = false, Reason = "max" };
            double cost = EnhCost(db, id, o.Enh + 1);
            if (o.Dupe < 1) return new EnhResult { Ok = false, Reason = "no_dupe", Cost = cost };
            if (save.Cur.Gold < cost) return new EnhResult { Ok = false, Reason = "no_gold", Cost = cost, Lack = cost - save.Cur.Gold };
            return new EnhResult { Ok = true, Reason = "", Cost = cost };
        }

        /// <summary>E-1: 강화 1번에 그 캐릭터의 중복 1개와 골드. 실패하지 않는다 (E-2). 되돌릴 수 없다 (E-7).</summary>
        public static EnhResult EnhOnce(RulesDb db, SaveState save, string id)
        {
            EnhResult c = EnhCheck(db, save, id);
            if (!c.Ok) return c;
            OwnedChar o = save.Chars[id];
            o.Dupe -= 1;
            save.Cur.Gold -= c.Cost;
            o.Enh += 1;
            return new EnhResult { Ok = true, Reason = "", Cost = c.Cost, HasEnh = true, Enh = o.Enh };
        }

        /// <summary>E-4: 한꺼번에 강화의 계획. 중복과 골드가 되는 데까지.</summary>
        public static EnhBulkPlan EnhBulkPlanOf(RulesDb db, SaveState save, string id)
        {
            OwnedChar o;
            bool has = save.Chars.TryGetValue(id, out o);
            double steps = 0, gold = 0;
            if (has)
            {
                double left = save.Cur.Gold;
                while (o.Enh + steps < db.EnhMax && steps < o.Dupe)
                {
                    double cost = EnhCost(db, id, o.Enh + steps + 1);
                    if (left < cost) break;
                    left -= cost;
                    gold += cost;
                    steps++;
                }
            }
            return new EnhBulkPlan { Ok = false, Steps = steps, Gold = gold, From = has ? o.Enh : 0, To = has ? o.Enh + steps : 0 };
        }

        public static EnhBulkPlan EnhBulk(RulesDb db, SaveState save, string id)
        {
            EnhBulkPlan plan = EnhBulkPlanOf(db, save, id);
            if (plan.Steps <= 0) return plan;
            OwnedChar o = save.Chars[id];
            o.Dupe -= plan.Steps;
            save.Cur.Gold -= plan.Gold;
            o.Enh += plan.Steps;
            plan.Ok = true;
            return plan;
        }

        /// <summary>캐릭터 목록의 "강화할 수 있다" 표시 (3.2).</summary>
        public static bool CanEnh(RulesDb db, SaveState save, string id)
        {
            return EnhCheck(db, save, id).Ok;
        }
    }
}
