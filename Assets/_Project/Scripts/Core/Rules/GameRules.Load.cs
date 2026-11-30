using System.Collections.Generic;

namespace PD.Core.Rules
{
    public static partial class GameRules
    {
        // ───── 저장 읽기 (HTML rules.js의 loadSave, loadInv, loadItems) ─────

        /// <summary>
        /// 저장의 JSON 글을 지금의 표에 맞춰 읽는다 (HTML <c>loadSave(db, raw)</c>에 글을 넘긴 것). 글이 없거나(null),
        /// JSON이 틀렸거나, 버전이 다르거나, 망가졌으면 null. 버전을 올리는 일(옮기기)은 이것을 부르기 전에 PD.Save가 한다.
        /// <paramref name="rand"/>: HTML은 <c>Math.random</c>을 쓴다. 안에서 <c>newSave</c>가 시작 지급의 상자를,
        /// 예전 저장(상자가 한 종류)이면 모자란 상자를 받을 때 종류를 정하느라 쓴다.
        /// </summary>
        public static SaveState LoadSave(RulesDb db, string raw, IRandom rand)
        {
            if (raw == null) return null;   // localStorage.getItem의 null: typeof가 'object'라 아래의 !s에서 null
            JsNode s;
            if (!JsJson.TryParse(raw, out s)) return null;
            return LoadSave(db, s, rand);
        }

        /// <summary>
        /// 읽어 온 저장(JSON.parse의 값)을 지금의 표에 맞춘다 (HTML <c>loadSave(db, raw)</c>에 객체를 넘긴 것). 셈의 차례까지 HTML 그대로다.
        /// 받은 값을 고치지 않는다. 버전이 다르거나 망가졌으면 null.
        /// </summary>
        public static SaveState LoadSave(RulesDb db, JsNode s, IRandom rand)
        {
            if (s == null || !s.Truthy() || !s.IsObjectLike || !s.Get("chars").Truthy() || !s.Get("cur").Truthy()) return null;
            double ver = s.Get("v").ToNumber();
            if (!(ver >= 1) || ver > RulesDb.SaveVersion) return null;   // 예전 버전을 올리는 곳 (PD.Save의 SaveMigrator). 지금은 1뿐이다
            SaveState o = NewSave(db, rand);
            JsNode cur = s.Get("cur");
            foreach (string k in RulesDb.CurIds) o.Cur.Set(k, Max(0, Or(cur.Get(k).ToNumber(), 0)));   // 시작 지급은 다시 주지 않는다
            o.Cur.Ball = Floor(o.Cur.Ball);
            if (db.RunCfg.BallCap > 0) o.Cur.Ball = Min(o.Cur.Ball, db.RunCfg.BallCap);
            double bm = s.Get("ball_mult").ToNumber();
            o.BallMult = bm > 0 ? bm : 1;
            o.FeverLeft = Max(0, Floor(Or(s.Get("fever_left").ToNumber(), 0)));
            o.Chars = new JsDict<OwnedChar>();
            JsNode chars = s.Get("chars");
            foreach (string id in chars.ForInKeys())
            {
                JsNode c = chars.Get(id);
                CharRow row;
                if (!c.Truthy() || !db.CharOf.TryGetValue(id, out row) || !(row.Hp > 0)) continue;   // 표에서 없어졌거나 능력치가 없는 ID는 읽지 않는다
                double enh = Max(0, Min(db.EnhMax, Floor(Or(c.Get("enh").ToNumber(), 0))));
                double dupe = Max(0, Min(db.EnhMax - enh, Floor(Or(c.Get("dupe").ToNumber(), 0))));
                o.Chars[id] = new OwnedChar { Enh = enh, Dupe = dupe };
            }
            // 가진 캐릭터가 한 명도 없으면 시작 캐릭터를 다시 준다. 뽑기권은 다시 주지 않는다 (02 예외 16)
            CharRow st = StartChar(db);
            if (o.Chars.Count == 0) o.Chars[st.Id] = new OwnedChar();
            o.NewChars = new JsDict<double>();
            JsNode nc = s.Get("new_chars");
            if (nc.Truthy())
                foreach (string id in nc.ForInKeys())
                    if (o.Chars.ContainsKey(id)) o.NewChars[id] = 1;
            // 덱: 표에 없는 ID와 못 가진 ID는 빼고 당긴다. 비어 있으면 알리지 않고 추천 편성으로 채운다 (D-11, 02 예외 15)
            var seen = new HashSet<string>(System.StringComparer.Ordinal);
            var deck = new List<string>();
            JsNode sd = s.Get("deck");
            if (sd.IsArray)
                foreach (JsNode x in sd.Items)
                {
                    string id = x.ToJsString();   // out.chars[id]: 열쇠는 String(id). 글이 아닌 값이 맞으면 HTML은 그 값을, 여기는 글을 둔다 (가정)
                    if (!o.Chars.ContainsKey(id) || seen.Contains(id)) continue;
                    seen.Add(id);
                    deck.Add(id);
                }
            o.Deck = Slice(deck, DeckMax(db));
            o.DeckManual = s.Get("deck_manual").Truthy();
            if (o.Deck.Count == 0) DeckAuto(db, o);
            // 스테이지. 예전 저장의 "고른 스테이지"(sel_id)는 읽지 않는다: 깬 스테이지에는 다시 들어갈 수 없다 (09 R-2)
            JsNode stg = s.Get("stage");
            double cid = stg.Truthy() ? Or(stg.Get("clear_id").ToNumber(), 0) : 0;
            int last = db.StageRows.Count - 1;
            if (db.StageIdx.ContainsKey(K(cid))) o.Stage.ClearId = cid;
            else if (cid > db.StageRows[last].Id) o.Stage.ClearId = db.StageRows.Count > 1 ? db.StageRows[last - 1].Id : 0;   // 표가 줄어 표 밖이면 다음에 깰 곳을 표의 마지막으로 (09 예외 11)
            else o.Stage.ClearId = 0;
            o.Stage.FailCnt = Max(0, Floor(stg.Truthy() ? Or(stg.Get("fail_cnt").ToNumber(), 0) : 0));
            // 뽑기
            JsNode g = s.Get("gacha");
            if (g.Truthy())
            {
                o.Gacha.DrawCnt = Max(0, Or(g.Get("draw_cnt").ToNumber(), 0));
                JsNode xc = g.Get("xconv");
                if (xc.Truthy())
                    foreach (string k in xc.ForInKeys()) o.Gacha.Xconv[k] = Max(0, Or(xc.Get(k).ToNumber(), 0));
            }
            JsNode flag = s.Get("flag");
            if (flag.Truthy() && flag.IsObjectLike)
                foreach (string k in flag.ForInKeys())
                    if (flag.Get(k).Truthy()) o.Flag[k] = 1;
            JsNode cc = s.Get("cc");
            if (cc.Truthy() && cc.IsObjectLike) o.Cc = cc.JsonClone();   // 지속 콘텐츠 (10). 모양은 content.js가 맞춘다 (U5)
            LoadInv(db, s, o, rand);
            LoadItems(db, s, o);
            // 설정
            JsNode set = s.Get("set");
            if (set.Truthy())
            {
                JsNode sound = set.Get("sound");
                o.Set.Sound = !(sound.IsBool && !sound.BoolValue);   // s.set.sound !== false
                JsNode speed = set.Get("speed");
                if (IndexOfStrict(Need(db.DungeonSpeeds, "cfg_dungeon.speeds"), speed)) o.Set.Speed = speed.NumberValue;
                JsNode burst = set.Get("burst");
                if (IndexOfStrict(db.PinballBursts, burst)) o.Set.Burst = burst.NumberValue;
                JsNode shot = set.Get("shot_mult");
                if (IndexOfStrict(db.PinballShotMults ?? new List<double> { 1 }, shot)) o.Set.ShotMult = shot.NumberValue;   // 핀볼 발사 배수 (09 W-1)
                o.Set.AutoAdvance = set.Get("auto_advance").Truthy() ? 1 : 0;
            }
            return o;
        }

        static void LoadInv(RulesDb db, JsNode s, SaveState o, IRandom rand)
        {
            var inv = new InventoryState();
            JsNode src = s.Get("inv");
            if (src.Truthy() && src.IsObjectLike)
            {
                JsNode boxes = src.Get("boxes");
                foreach (string b in RulesDb.BoxIds)
                    inv.Boxes[b] = Max(0, Floor(Or((boxes.Truthy() ? boxes.Get(b) : boxes).ToNumber(), 0)));
                JsNode stacks = src.Get("stacks");
                if (stacks.Truthy())
                    foreach (string id in stacks.ForInKeys())
                    {
                        JsNode t = stacks.Get(id);
                        double n = Max(0, Floor(Or((t.Truthy() ? t.Get("n") : t).ToNumber(), 0)));
                        if (!T(n)) continue;
                        EquipRow e;
                        double gr = db.EquipOf.TryGetValue(id, out e) ? e.Grade : Max(1, Min(6, Floor(Or(t.Get("g").ToNumber(), 1))));   // 표에서 빠진 장비도 남는다 (예외 20)
                        inv.Stacks[id] = new EquipStack
                        {
                            N = n, G = gr, Lock = t.Get("lock").Truthy() ? 1 : 0, Fresh = t.Get("fresh").Truthy() ? 1 : 0,
                            Got = Max(0, Floor(Or(t.Get("got").ToNumber(), 0))),
                        };
                    }
                inv.Seq = Max(0, Floor(Or(src.Get("seq").ToNumber(), 0)));
                inv.AutoSell = Max(0, Min(6, Floor(Or(src.Get("auto_sell").ToNumber(), 0))));
                JsNode sort = src.Get("sort");
                if (sort.IsString && (sort.StringValue == "grade" || sort.StringValue == "part" || sort.StringValue == "enh" || sort.StringValue == "got")) inv.Sort = sort.StringValue;
            }
            o.Inv = inv;
            // 예전 저장: 상자가 한 종류(cur.box)뿐이었다. 종류마다의 수가 합과 다르면 모자란 만큼을 box_part_rate로 나눠 넣는다 (구현의 가정)
            double lack = Max(0, Floor(Or(s.Get("cur").Get("box").ToNumber(), 0)) - BoxTotal(o));
            if (T(lack)) AddBoxes(db, o, lack, rand);
            o.Cur.Box = BoxTotal(o);
        }

        static void LoadItems(RulesDb db, JsNode s, SaveState o)
        {
            var items = new JsDict<EquipItem>();
            JsNode sinv = s.Get("inv");
            JsNode src = sinv.Truthy() ? sinv.Get("items") : sinv;
            var inv = o.Inv;
            inv.Useq = Max(0, Floor(Or((sinv.Truthy() ? sinv.Get("useq") : sinv).ToNumber(), 0)));
            if (src.Truthy() && src.IsObjectLike)
                foreach (string uid in src.ForInKeys())
                {
                    JsNode it = src.Get(uid);
                    if (!it.Truthy()) continue;
                    JsNode idn = it.Get("id");
                    if (!idn.IsString) continue;
                    string id = idn.StringValue;
                    EquipRow e;
                    bool known = db.EquipOf.TryGetValue(id, out e);
                    string part;
                    if (known) part = e.Part;
                    else
                    {
                        JsNode ip = it.Get("part");
                        if (ip.IsString && IsPart(ip.StringValue)) part = ip.StringValue;
                        else
                        {
                            int cut = id.IndexOf('_');
                            part = cut < 0 ? id : id.Substring(0, cut);   // it.id.split('_')[0]
                        }
                    }
                    if (!IsPart(part)) continue;
                    double gr = known ? e.Grade : Max(1, Min(6, Floor(Or(it.Get("g").ToNumber(), 1))));   // 표에서 빠진 장비도 능력치가 그대로다 (04 예외 15)
                    items[uid] = new EquipItem
                    {
                        Id = id, Part = part, G = gr, Enh = Max(0, Floor(Or(it.Get("enh").ToNumber(), 0))), By = "",   // 최대가 내려가도 단계는 둔다 (예외 16)
                        Lock = it.Get("lock").Truthy() ? 1 : 0, Got = Max(0, Floor(Or(it.Get("got").ToNumber(), 0))),
                    };
                    string digits;
                    if (UidNumber(uid, out digits)) inv.Useq = Max(inv.Useq, JsNum.Parse(digits));   // /^e(\d+)$/
                }
            inv.Items = items;
            JsNode schars = s.Get("chars");
            foreach (string id in o.Chars.Keys())
            {
                var eq = new JsDict<string>();
                JsNode sc = schars.Get(id);
                JsNode se = sc.Truthy() ? sc.Get("eq") : sc;
                if (se.Truthy())
                    foreach (string p in RulesDb.Parts)
                    {
                        string uid = se.Get(p).ToJsString();   // items[uid]: 열쇠는 String(uid). 글이 아닌 값이 맞으면 HTML은 그 값을, 여기는 글을 둔다 (가정)
                        EquipItem it;
                        if (items.TryGetValue(uid, out it) && it.Part == p && !T(it.By))
                        {
                            it.By = id;
                            eq[p] = uid;
                        }
                    }
                o.Chars[id].Eq = eq;
            }
            foreach (string uid in items.Keys())
            {
                EquipItem it;
                if (items.TryGetValue(uid, out it) && !T(it.By) && !(it.Enh > 0)) MergeBack(o, uid);   // 낀 캐릭터가 없어진 +0은 쌓인 칸으로
            }
        }

        static bool IsPart(string p)
        {
            return System.Array.IndexOf(RulesDb.Parts, p) >= 0;
        }

        /// <summary>JS <c>/^e(\d+)$/.exec(uid)</c>: e 뒤가 모두 ASCII 숫자(하나 이상)면 그 숫자들.</summary>
        static bool UidNumber(string uid, out string digits)
        {
            digits = null;
            if (uid.Length < 2 || uid[0] != 'e') return false;
            for (int i = 1; i < uid.Length; i++)
                if (uid[i] < '0' || uid[i] > '9') return false;
            digits = uid.Substring(1);
            return true;
        }

        /// <summary>JS <c>list.indexOf(v) &gt;= 0</c> (<c>===</c>: 수끼리만, NaN은 같지 않고 +0과 -0은 같다).</summary>
        static bool IndexOfStrict(List<double> list, JsNode v)
        {
            if (!v.IsNumber) return false;
            foreach (double x in list)
                if (x == v.NumberValue) return true;
            return false;
        }

        static List<double> Need(List<double> list, string what)
        {
            if (list == null) throw new System.InvalidOperationException("TypeError: 표에 " + what + "가 없다");
            return list;
        }

        /// <summary>JS <c>a.slice(0, end)</c> (end는 정수로 자른다: NaN은 0, 음수는 끝에서).</summary>
        static List<string> Slice(List<string> a, double end)
        {
            double e = double.IsNaN(end) ? 0 : double.IsInfinity(end) ? end : System.Math.Truncate(end);
            int n = a.Count;
            double fin = e < 0 ? System.Math.Max(n + e, 0) : System.Math.Min(e, n);
            return a.GetRange(0, (int)fin);
        }
    }
}
