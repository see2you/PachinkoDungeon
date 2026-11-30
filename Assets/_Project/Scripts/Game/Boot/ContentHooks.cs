using System;
using PD.Core.Content;

namespace PD.Game
{
    /// <summary>
    /// 게임 곳곳에서 지속 콘텐츠를 세는 창구 (HTML game.js 곳곳의 <c>Content.bump</c>, <c>Content.achAdd</c>, <c>Content.jackpotShot</c>).
    /// 다른 화면은 이것만 부르면 된다: 예) 뽑기 <c>ContentHooks.Mission(s, "gacha", n); ContentHooks.Achieve(s, "ach_gacha", n);</c>,
    /// 강화 <c>Mission(s, "enh", 단계)</c>와 <c>Achieve(s, "ach_char_enh_sum", 단계)</c>, 상자 열기 <c>Mission(s, "box_open", n)</c>와 <c>Achieve(s, "ach_box_open", n)</c>·<c>Achieve(s, "ach_equip_epic", 영웅 이상)</c>,
    /// 던전 한 판 <c>Mission(s, "dungeon_run", 1)</c>와 <c>Achieve(s, "ach_dungeon_run", 1)</c>, 몬스터 처치 <c>Achieve(s, "ach_mon_kill", 1)</c>, 룰렛의 가장 큰 칸 <c>Achieve(s, "ach_roulette_max", 1)</c>.
    /// 켜기 전이면 아무것도 하지 않는다. UnityEngine을 쓰지 않는다.
    /// </summary>
    public static class ContentHooks
    {
        /// <summary>미션을 센다 (period 없이: 일일·주간 모두). 바뀐 것이 있으면 true.</summary>
        public static bool Mission(GameSession s, string type, double n)
        {
            ContentLobby c = ContentGame.Of(s);
            if (c == null) return false;
            bool changed = ContentRules.Bump(c.Db, s.Save, type, n);
            if (changed) s.Touch();
            return changed;
        }

        /// <summary>업적(sum)을 센다.</summary>
        public static void Achieve(GameSession s, string id, double n)
        {
            ContentLobby c = ContentGame.Of(s);
            if (c == null) return;
            ContentRules.AchAdd(c.Db, s.Save, id, n);
            s.Touch();
        }

        /// <summary>핀볼: 쏘는 순간의 잭팟 배수 (HTML <c>Content.jackpotShot(DB, save, nowTs(), k)</c>, 아니면 0).</summary>
        public static Func<double, double> Jackpot(GameSession s)
        {
            ContentLobby c = ContentGame.Of(s);
            if (c == null) return null;
            return delegate (double k) { return ContentRules.JackpotShot(c.Db, s.Save, ContentGame.NowTs(), k); };
        }

        /// <summary>핀볼 판이 세는 미션과 업적을 잇는다 (쏜 구슬, 한 묶음을 끝까지, 고리, 피버, 핀볼의 뽑기권).</summary>
        public static void Pinball(GameSession s, SaveWallet w)
        {
            if (w == null || ContentGame.Of(s) == null) return;
            w.OnMission = delegate (string type, double n) { Mission(s, type, n); };
            w.OnAchieve = delegate (string id, double n) { Achieve(s, id, n); };
        }
    }
}
