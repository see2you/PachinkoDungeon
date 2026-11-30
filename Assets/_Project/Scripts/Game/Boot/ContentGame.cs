using System;
using System.Collections.Generic;
using PD.Core.Content;
using PD.Data;

namespace PD.Game
{
    /// <summary>
    /// 켠 게임 하나의 지속 콘텐츠 (HTML game.js의 전역 <c>Content</c>와 그 화면의 상태: msTab, codexTab, ccChecked, lastGold …).
    /// 게임(<see cref="GameSession"/>)마다 하나를 만들고, 만들 때 저장의 모양을 맞추고 끈 동안의 시간을 더한다 (HTML <c>start()</c>의 norm·touch).
    /// 시각은 기기의 시계(유닉스 밀리초, HTML <c>Date.now()</c>), 시간대는 기기의 것. UnityEngine을 쓰지 않는다.
    /// </summary>
    public static class ContentGame
    {
        static GameSession _for;
        static ContentLobby _lobby;

        /// <summary>HTML <c>Date.now()</c>.</summary>
        public static double NowTs()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        /// <summary>이 게임의 지속 콘텐츠. 처음 부르면 만든다 (켜기 전이면 null).</summary>
        public static ContentLobby Of(GameSession s)
        {
            if (s == null || s.Tables == null || s.Tables.Tables == null || s.Save == null) return null;
            if (!ReferenceEquals(_for, s) || _lobby == null)
            {
                ContentDb db = ContentJson.DbFromTables(s.Tables.Tables, s.Db);
                _lobby = new ContentLobby(db, s.Save, s.Rand, NowTs, ContentJson.PartNames(s.Tables.Tables) ?? ResultView.DefaultPartName);
                _for = s;
                GameSession ss = s;
                _lobby.OnFlush = delegate { ss.Touch(); };          // 로비 화면이 있으면 그쪽이 바로 쓰기로 바꾼다
                _lobby.OnTouchSave = delegate { ss.Touch(); };
                _lobby.ChainCleared = delegate                     // HTML의 전역 chain: 던전 장면에서는 그 판의 것, 밖에서는 방금 끝난 것
                {
                    DungeonSession.ChainInfo c = ss.ActiveDungeon != null ? ss.ActiveDungeon.Chain : ss.Chain;
                    return c != null ? c.Cleared.Count : double.NaN;
                };
                _lobby.DungeonTick = delegate { if (ss.ActiveDungeon != null) ss.ActiveDungeon.MultMaxTick(); };
                _lobby.Boot();
                s.Touch();
            }
            return _lobby;
        }

        /// <summary>앞 판의 것을 지운다 (에디터의 "도메인을 다시 읽지 않고 플레이").</summary>
        public static void Reset()
        {
            _for = null;
            _lobby = null;
        }
    }
}
