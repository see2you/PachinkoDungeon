using System.Collections.Generic;
using PD.Core;
using PD.Core.Rules;

namespace PD.Save
{
    /// <summary>
    /// 저장(<see cref="SaveState"/>)을 JSON 글로 쓴다. HTML <c>game.js</c>의 <c>JSON.stringify(save)</c>와 한 글자도 같은 글이 나온다:
    /// 칸의 차례는 <c>newSave</c>가 만든 객체의 차례(지속 콘텐츠 <c>cc</c>는 맨 뒤), 사전의 열쇠는 JS 객체의 차례(<see cref="JsDict{T}"/>),
    /// 수는 <c>String(수)</c>(NaN과 무한은 null). 읽기는 <see cref="GameRules.LoadSave(RulesDb, string, IRandom)"/>.
    /// </summary>
    public static class SaveJson
    {
        /// <summary>JSON.stringify(save).</summary>
        public static string Stringify(SaveState s)
        {
            return JsJson.Stringify(ToNode(s));
        }

        /// <summary>저장을 JSON 값으로 (HTML의 저장 객체와 같은 모양).</summary>
        public static JsNode ToNode(SaveState s)
        {
            var o = JsNode.NewObject();
            o.Set("v", N(s.V));
            var cur = JsNode.NewObject();
            cur.Set("gold", N(s.Cur.Gold));
            cur.Set("exp", N(s.Cur.Exp));
            cur.Set("box", N(s.Cur.Box));
            cur.Set("ticket", N(s.Cur.Ticket));
            cur.Set("xticket", N(s.Cur.Xticket));
            cur.Set("ball", N(s.Cur.Ball));
            foreach (string k in s.Cur.Extra.Keys()) cur.Set(k, N(s.Cur.Extra[k]));   // 표에 없는 재화 (grant_start 등이 만든 칸)
            o.Set("cur", cur);
            o.Set("ball_mult", N(s.BallMult));
            o.Set("fever_left", N(s.FeverLeft));
            var chars = JsNode.NewObject();
            foreach (string id in s.Chars.Keys())
            {
                OwnedChar c = s.Chars[id];
                var co = JsNode.NewObject();
                co.Set("enh", N(c.Enh));
                co.Set("dupe", N(c.Dupe));
                var eq = JsNode.NewObject();
                foreach (string p in c.Eq.Keys()) eq.Set(p, JsNode.Str(c.Eq[p]));
                co.Set("eq", eq);
                chars.Set(id, co);
            }
            o.Set("chars", chars);
            o.Set("new_chars", Nums(s.NewChars));
            var deck = JsNode.NewArray();
            foreach (string id in s.Deck) deck.Add(JsNode.Str(id));
            o.Set("deck", deck);
            o.Set("deck_manual", JsNode.Bool(s.DeckManual));
            var stage = JsNode.NewObject();
            stage.Set("clear_id", N(s.Stage.ClearId));
            stage.Set("fail_cnt", N(s.Stage.FailCnt));
            o.Set("stage", stage);
            var gacha = JsNode.NewObject();
            gacha.Set("draw_cnt", N(s.Gacha.DrawCnt));
            gacha.Set("xconv", Nums(s.Gacha.Xconv));
            o.Set("gacha", gacha);
            o.Set("flag", Nums(s.Flag));
            var set = JsNode.NewObject();
            set.Set("sound", JsNode.Bool(s.Set.Sound));
            set.Set("speed", N(s.Set.Speed));
            set.Set("burst", double.IsNaN(s.Set.Burst) ? JsNode.Undefined : N(s.Set.Burst));   // bursts가 비면 undefined (JSON에 쓰지 않는다)
            set.Set("auto_advance", N(s.Set.AutoAdvance));
            set.Set("shot_mult", N(s.Set.ShotMult));
            o.Set("set", set);
            o.Set("inv", InvNode(s.Inv));
            if (s.Cc != null) o.Set("cc", s.Cc);
            return o;
        }

        static JsNode InvNode(InventoryState inv)
        {
            var o = JsNode.NewObject();
            o.Set("boxes", Nums(inv.Boxes));
            var stacks = JsNode.NewObject();
            foreach (string id in inv.Stacks.Keys())
            {
                EquipStack t = inv.Stacks[id];
                var x = JsNode.NewObject();
                x.Set("n", N(t.N));
                x.Set("g", N(t.G));
                x.Set("lock", N(t.Lock));
                x.Set("fresh", N(t.Fresh));
                x.Set("got", N(t.Got));
                stacks.Set(id, x);
            }
            o.Set("stacks", stacks);
            var items = JsNode.NewObject();
            foreach (string uid in inv.Items.Keys())
            {
                EquipItem t = inv.Items[uid];
                var x = JsNode.NewObject();
                x.Set("id", S(t.Id));
                x.Set("part", S(t.Part));
                x.Set("g", N(t.G));
                x.Set("enh", N(t.Enh));
                x.Set("by", S(t.By));
                x.Set("lock", N(t.Lock));
                x.Set("got", N(t.Got));
                items.Set(uid, x);
            }
            o.Set("items", items);
            o.Set("useq", N(inv.Useq));
            o.Set("seq", N(inv.Seq));
            o.Set("auto_sell", N(inv.AutoSell));
            o.Set("sort", S(inv.Sort));
            return o;
        }

        static JsNode Nums(JsDict<double> d)
        {
            var o = JsNode.NewObject();
            foreach (string k in d.Keys()) o.Set(k, N(d[k]));
            return o;
        }

        static JsNode N(double x)
        {
            return JsNode.Num(x);
        }

        static JsNode S(string x)
        {
            return x == null ? JsNode.Undefined : JsNode.Str(x);
        }
    }
}
