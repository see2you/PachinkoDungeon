using System;
using PD.Core;
using PD.Data;

namespace PD.Game
{
    /// <summary>타일 하나의 자리 (HTML <c>tileOf</c>의 결과): 왼쪽 위 (X, Y)와 가운데 (Cx, Cy). 판 좌표 (설계 단위).</summary>
    public struct TilePoint
    {
        public double X, Y, Cx, Cy;
    }

    /// <summary>
    /// 로비의 덱 무대: 비스듬한 타일 판 3 × 3 (HTML game.js의 <c>drawLobbyStage</c>, <c>tileOf</c>, <c>tilePath</c>. UI의 격자_구도.html의 BL).
    /// 칸의 폭(<c>box.clientWidth</c>)에서 그릴 크기(cssW × cssH)와 배율 k, 판의 왼쪽(B.x0)을 HTML과 같은 셈으로 낸다. 그리기는 화면 쪽이 한다.
    /// 판 좌표(설계 단위)에 k를 곱하면 그릴 크기의 좌표다. 확인: Tests/Golden/u4b_lobby.json의 tile.
    /// </summary>
    public sealed class TileBoard
    {
        public const int Rows = 3;
        public const int Cols = 3;

        public double CssW, CssH, K;
        public double X0, Y0, W, H, Shear;
        /// <summary>캐릭터를 그리는 배율 (HTML <c>sc = L.key / 330</c>: 설계 키 330을 판의 key로).</summary>
        public double CharScale;

        public static TileBoard Lobby(LobbyTileCfg L, double boxWidth)
        {
            var b = new TileBoard();
            b.CssW = Math.Max(200, Math.Min(420, boxWidth - 12));
            double stage = L.StageH != 0 && !double.IsNaN(L.StageH) ? L.StageH : L.H;    // L.stage_h || L.H
            b.CssH = JsMath.Round(stage) + 54;
            b.K = Math.Min(b.CssW / L.W, b.CssH / L.H);
            b.X0 = (b.CssW - L.W * b.K) / 2 / b.K + L.X0;
            b.Y0 = L.Y0;
            b.W = L.TileW;
            b.H = L.TileH;
            b.Shear = L.Shear;
            b.CharScale = L.Key / 330;
            return b;
        }

        /// <summary>HTML <c>tileOf(B, r, c, rows)</c>. r: 줄(0이 뒤), c: 칸(0이 왼쪽).</summary>
        public TilePoint TileOf(int r, int c, int rows = Rows)
        {
            double x = X0 + c * W + (rows - 1 - r) * Shear, y = Y0 + r * H;
            return new TilePoint { X = x, Y = y, Cx = x + W / 2 - Shear / 2, Cy = y + H / 2 };
        }
    }
}
