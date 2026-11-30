using System;
using System.Collections.Generic;

namespace PD.Core.Rules
{
    /// <summary>
    /// 판 사이의 규칙: 계정 레벨, 능력치와 전투력, 저장의 시작, 뽑기, 강화, 인벤토리와 상자, 장비, 덱 편성, 스킬, 스테이지 진행과 구슬.
    /// HTML <c>js/rules.js</c>의 같은 이름 함수를 셈의 차례까지 그대로 옮겼다 (규칙의 원본: System/01, 02, 04, 05, 07, 09, 10과 표).
    /// 화면을 모르고, 난수는 <see cref="IRandom"/>으로 받는다 (HTML은 <c>Math.random</c>을 쓴다: 부르는 쪽이 하나를 넘긴다).
    /// 저장 읽기(<c>loadSave</c>)는 GameRules.Load.cs (U3-a), 수의 표기(<c>fmtNum</c>)는 GameRules.Format.cs (U4-a). 표의 검사(<c>validate</c>)는 PD.Data의 TableCheck (U3-b).
    /// 확인: Tests/Golden/u2d_rules.json (HTML의 rules.js를 node로 돌린 결과와 한 글자도 다르지 않은지).
    /// </summary>
    public static partial class GameRules
    {
        // ───── JS처럼 셈하기 ─────

        /// <summary>JS의 <c>String(수)</c> (객체의 열쇠로 쓸 때).</summary>
        static string K(double x)
        {
            return JsNum.ToString(x);
        }

        /// <summary>JS의 참거짓 (0, NaN이 거짓).</summary>
        static bool T(double x)
        {
            return x != 0 && !double.IsNaN(x);
        }

        static bool T(string s)
        {
            return !string.IsNullOrEmpty(s);
        }

        /// <summary>JS의 <c>x || 기본값</c>.</summary>
        static double Or(double x, double fallback)
        {
            return T(x) ? x : fallback;
        }

        /// <summary>JS <c>Math.max(a, b)</c> (NaN이 있으면 NaN, +0이 -0보다 크다).</summary>
        static double Max(double a, double b)
        {
            if (double.IsNaN(a) || double.IsNaN(b)) return double.NaN;
            if (a > b) return a;
            if (b > a) return b;
            if (a == 0 && (IsNegZero(a) && !IsNegZero(b))) return b;
            return a;
        }

        /// <summary>JS <c>Math.min(a, b)</c> (NaN이 있으면 NaN, -0이 +0보다 작다).</summary>
        static double Min(double a, double b)
        {
            if (double.IsNaN(a) || double.IsNaN(b)) return double.NaN;
            if (a < b) return a;
            if (b < a) return b;
            if (a == 0 && (!IsNegZero(a) && IsNegZero(b))) return b;
            return a;
        }

        static bool IsNegZero(double x)
        {
            return x == 0 && BitConverter.DoubleToInt64Bits(x) < 0;
        }

        static double Floor(double x)
        {
            return Math.Floor(x);
        }

        // ───── 계정 레벨 (07 L-1 ~ L-10) ─────

        /// <summary>표의 마지막 줄 뒤는 앞 레벨의 need_exp × need_exp_growth로 잇는다 (L-5). 이은 값은 db에 기억해 둔다.</summary>
        static void LevelExtend(RulesDb db)
        {
            int L = db.LvNeed.Count;
            double growth = Or(db.LevelCfg.NeedExpGrowth, 1);
            double need = Max(1, JsMath.Round(db.LvNeed[L - 1] * growth));
            db.LvNeed.Add(need);
            db.LvCum.Add(db.LvCum[db.LvCum.Count - 1] + need);
        }

        /// <summary>그 레벨의 계정 보너스 (L-4). 표에 있으면 표의 값, 뒤는 (1 + acc_stat_step)^(레벨 − 1).</summary>
        public static double LevelStatMult(RulesDb db, double level)
        {
            LevelRow r = RowAt(db.Levels, level - 1);
            if (r != null && r.StatMult > 0) return r.StatMult;
            return JsMath.Pow(1 + Or(db.LevelCfg.AccStatStep, 0), level - 1);
        }

        /// <summary>JS의 <c>배열[i]</c>: 정수 번호가 안이면 그 줄, 아니면 undefined(null).</summary>
        static TRow RowAt<TRow>(List<TRow> list, double i) where TRow : class
        {
            if (!(i >= 0) || i != Math.Floor(i) || i >= list.Count) return null;
            return list[(int)i];
        }

        /// <summary>레벨은 누적 경험치와 표에서 계산한다. 따로 저장하지 않는다 (L-2).</summary>
        public static LevelInfo LevelInfo(RulesDb db, double totalExp)
        {
            double exp = Max(0, Or(totalExp, 0));
            List<double> cum = db.LvCum;
            while (cum[cum.Count - 1] <= exp) LevelExtend(db);
            int lo = 1, hi = cum.Count - 1;   // cum[lo] <= exp < cum[hi]
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (cum[mid] <= exp) lo = mid;
                else hi = mid;
            }
            double need = db.LvNeed[lo], cur = exp - cum[lo];
            return new LevelInfo { Level = lo, Cur = cur, Need = need, Max = false, Ratio = need > 0 ? cur / need : 0, StatMult = LevelStatMult(db, lo) };
        }

        public static double AccMult(RulesDb db, SaveState save)
        {
            return LevelInfo(db, save.Cur.Exp).StatMult;
        }

        // ───── 캐릭터의 능력치와 전투력 ─────

        public static double StatMult(RulesDb db, double enh)
        {
            return enh > 0 ? db.EnhOf[K(Min(enh, db.EnhMax))].StatMult : 1;
        }

        /// <summary>
        /// 강화 단계(E-5)와 계정 보너스(L-4, L-8), 장비의 배율(04 T-2, T-5)이 들어간 능력치. 체력과 공격에 곱한다. 회복량은 공격에서 나온다.
        /// acc를 주지 않으면(0이나 NaN) 1, em을 주지 않으면(null) 1이다.
        /// </summary>
        public static CharStats CharStats(RulesDb db, string id, double enh, double acc = double.NaN, EqMultiplier em = null)
        {
            CharRow c = db.CharOf[id];
            double m = StatMult(db, Or(enh, 0)) * (acc > 0 ? acc : 1);
            double ea = em != null && em.Atk > 0 ? em.Atk : 1, eh = em != null && em.Hp > 0 ? em.Hp : 1;
            double atk = c.Atk * m * ea, healCd = c.HealMult > 0 ? Or(c.HealSec, 0) : 0;
            return new CharStats
            {
                Id = c.Id, Name = c.Name, Grade = c.Grade, Role = c.Role, Enh = Or(enh, 0), AtkType = T(c.AtkType) ? c.AtkType : "",
                Hp = Max(1, JsMath.Round(c.Hp * m * eh)), Atk = atk, Cd = c.AtkIntervalSec,
                Guard = c.GuardMult, Aoe = c.BasicAoe == 1,
                Heal = healCd > 0 ? JsMath.Round(c.HealMult * atk) : 0, HealCd = healCd,
                HealPs = healCd > 0 ? (c.HealMult * atk) / healCd : 0,
            };
        }

        /// <summary>
        /// 전투력의 재료 (cp 표의 note, 밸런스 문서 12의 5장). 버티는 힘 E = (체력 + heal_sec × 초당 회복) ÷ guard_mult,
        /// 공격 D = 공격 ÷ 공격 간격 × (모두를 치면 aoe_mult).
        /// </summary>
        public static CpPart CpPartOf(RulesDb db, CharStats s)
        {
            return new CpPart { Hp = s.Hp, G = s.Guard, D = (s.Atk / s.Cd) * (s.Aoe ? db.Cp.AoeMult : 1), H = s.HealPs };
        }

        /// <summary>덱 전투력 = k × (1명이면 solo_mult) × √(Σ_i E_i × (i번째와 그 뒤 자리의 D의 합)). E_i의 회복은 i번째와 그 뒤 자리의 회복을 더한다.</summary>
        public static double CpOfParts(RulesDb db, IList<CpPart> parts)
        {
            int n = parts.Count;
            if (n == 0) return 0;
            double sum = 0, dTail = 0, hTail = 0;
            for (int i = n - 1; i >= 0; i--)
            {
                CpPart p = parts[i];
                dTail += p.D;
                hTail += p.H;
                sum += ((p.Hp + db.Cp.HealSec * hTail) / p.G) * dTail;
            }
            return db.Cp.K * (n == 1 ? db.Cp.SoloMult : 1) * Math.Sqrt(sum);
        }

        /// <summary>캐릭터 한 명의 전투력 = k × √(E × D). 덱 전투력은 캐릭터 전투력의 합이 아니다.</summary>
        public static double CharCp(RulesDb db, string id, double enh, double acc = double.NaN, EqMultiplier em = null)
        {
            CpPart p = CpPartOf(db, CharStats(db, id, enh, acc, em));
            return db.Cp.K * Math.Sqrt(((p.Hp + db.Cp.HealSec * p.H) / p.G) * p.D);
        }

        public static double OwnedCp(RulesDb db, SaveState save, string id)
        {
            OwnedChar o;
            return save.Chars.TryGetValue(id, out o) ? CharCp(db, id, o.Enh, AccMult(db, save), EqMult(db, save, id)) : 0;
        }

        static List<CpPart> PartsOf(RulesDb db, SaveState save, IList<string> ids)
        {
            double acc = AccMult(db, save);
            var list = new List<CpPart>(ids.Count);
            foreach (string id in ids) list.Add(CpPartOf(db, CharStats(db, id, save.Chars[id].Enh, acc, EqMult(db, save, id))));
            return list;
        }

        /// <summary>ids의 순서로 선 덱의 전투력. ids를 주지 않으면(null) 지금의 덱이다.</summary>
        public static double DeckCp(RulesDb db, SaveState save, IList<string> ids = null)
        {
            return CpOfParts(db, PartsOf(db, save, ids ?? save.Deck));
        }

        /// <summary>권장 전투력과의 차이 (D-12, cp의 band). rec가 0보다 크지 않으면 null. 낮아도 입장을 막지 않는다.</summary>
        public static CpBandRow CpBand(RulesDb db, double cp, double rec)
        {
            if (!(rec > 0)) return null;
            double ratio = cp / rec;
            foreach (CpBandRow b in db.Cp.Band)
                if (b.MaxRatioIsNull || ratio < b.MaxRatio) return b;
            return db.Cp.Band.Count > 0 ? db.Cp.Band[db.Cp.Band.Count - 1] : null;
        }
    }
}
