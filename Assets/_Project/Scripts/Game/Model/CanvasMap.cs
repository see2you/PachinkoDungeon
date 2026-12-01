using System;

namespace PD.Game
{
    /// <summary>
    /// 던전 캔버스의 판 좌표(가장자리 13을 뺀 406 × 648)를 화면 요소(HTML #dun과 같은 352 × 628)의 자리로 옮긴다. DungeonCanvasView가 쓴다.
    /// HTML(game.js drawDungeon)은 setTransform(sx, 0, 0, sy)으로 가로(352 / 406)와 세로(628 / 648)를 따로 늘려 원도 세로로 긴 타원(약 1.12배)이 된다.
    /// 2026-12-01 현의 폰 확인(고칠 것 4: "클리어 룰렛이 세로로 긴 타원")으로 유니티는 다음 둘만 HTML과 달리 같은 배율로 그린다.
    /// <list type="bullet">
    /// <item>원(arc): 가운데는 HTML처럼 옮기고 반지름은 세로 배율 하나로 (방 진행의 점, 구슬 아이콘, 룰렛).</item>
    /// <item>같은 배율 구역(<see cref="CanvasRec.UniformBegin"/> ~ <see cref="CanvasRec.UniformEnd"/>, 룰렛의 바퀴): 구역의 가운데를 HTML처럼 옮기고
    /// 그 둘레를 세로 배율 하나로 (칸의 글도 바퀴 위에 맞는다). 세로의 자리는 HTML과 같고 가로만 넓어진다.</item>
    /// </list>
    /// 판의 크기와 요소의 크기는 PanelSettings(390 × 760 틀을 화면에 Expand로 맞춤)가 가로세로를 같이 늘리므로 폰의 화면 비율과 상관없다 (<see cref="PanelFit"/>).
    /// </summary>
    public sealed class CanvasMap
    {
        public const double Edge = 13, DesignW = 432 - Edge * 2, DesignH = 674 - Edge * 2;

        double _ucx, _ucy;

        /// <summary>요소의 크기 (패널 px).</summary>
        public double Width, Height;
        /// <summary>같은 배율 구역 안인가.</summary>
        public bool Uniform { get; private set; }

        public CanvasMap(double width, double height)
        {
            Width = width;
            Height = height;
        }

        public double Sx
        {
            get { return Width / DesignW; }
        }

        public double Sy
        {
            get { return Height / DesignH; }
        }

        /// <summary>같은 배율 구역의 시작: (cx, cy)는 판 좌표 (지금의 변환을 건 뒤).</summary>
        public void Begin(double cx, double cy)
        {
            Uniform = true;
            _ucx = cx;
            _ucy = cy;
        }

        public void End()
        {
            Uniform = false;
        }

        /// <summary>판 좌표 (변환을 건 뒤) → 요소 안의 자리.</summary>
        public void Map(double x, double y, out double px, out double py)
        {
            if (Uniform)
            {
                double s = Sy;
                px = (_ucx - Edge) * Sx + (x - _ucx) * s;
                py = (_ucy - Edge) * Sy + (y - _ucy) * s;
                return;
            }
            px = (x - Edge) * Sx;
            py = (y - Edge) * Sy;
        }

        /// <summary>원의 반지름 (판 좌표, 변환의 배율을 곱한 뒤) → 화면 (가로세로 같은 배율).</summary>
        public double Radius(double r)
        {
            return r * Sy;
        }

        /// <summary>원 위의 점 (가운데 cx, cy와 반지름 r은 판 좌표, 각 a 라디안) → 요소 안. 화면에서 늘 둥글다.</summary>
        public void ArcPoint(double cx, double cy, double r, double a, out double px, out double py)
        {
            Map(cx, cy, out px, out py);
            double rr = Radius(r);
            px += Math.Cos(a) * rr;
            py += Math.Sin(a) * rr;
        }

        /// <summary>선의 굵기 배율: 같은 배율 구역은 세로 배율, 밖은 HTML처럼 가로세로의 가운데.</summary>
        public double LineScale
        {
            get { return Uniform ? Sy : (Sx + Sy) / 2; }
        }

        /// <summary>글의 가로 몫 (글은 세로 배율로 크기를 정하고 가로를 이만큼): 밖은 HTML처럼 Sx / Sy, 같은 배율 구역은 1.</summary>
        public double TextScaleX
        {
            get { return Uniform || Sy <= 0 ? 1 : Sx / Sy; }
        }
    }

    /// <summary>
    /// PanelSettings의 Scale With Screen Size (UI Toolkit, 기준 390 × 760)가 화면 px로 늘리는 배율. 가로세로가 늘 같다.
    /// 메뉴 PD/Build Scenes가 Expand로 둔다: 틀 전체가 화면 안에 들어오고 남는 곳은 레터박스 (HTML의 모바일 틀 PD_FIT과 같다).
    /// </summary>
    public static class PanelFit
    {
        public const double RefW = 390, RefH = 760;

        /// <summary>Expand: min(화면 폭 / 390, 화면 높이 / 760).</summary>
        public static double Expand(double screenW, double screenH)
        {
            return Math.Min(screenW / RefW, screenH / RefH);
        }
    }

    /// <summary>
    /// 캔버스 글의 바깥선 (HTML strokeText: 선의 가운데가 글자의 가장자리라 바깥으로 lineWidth / 2). 유니티는 같은 글을 바깥선 색으로
    /// 여덟 방향에 lineWidth / 2만큼 비껴 놓고 그 위에 글을 놓는다 (CanvasLabels). USS의 글자 바깥선(-unity-text-outline)은 쓰지 않는다:
    /// 글꼴 그림(SDF)의 여유를 넘는 굵기에서 옆 글자의 조각이 흐린 사본처럼 비치고, 글자를 안쪽으로도 깎아 HTML과 다른 글꼴처럼 보였다 (2026-12-01 폰 확인 고칠 것 4).
    /// </summary>
    public static class TextStroke
    {
        /// <summary>비껴 놓는 방향의 수.</summary>
        public const int Directions = 8;

        /// <summary>바깥선의 비낌 (화면 px): (dx, dy) 여덟. 반지름 = lineWidth / 2 × 세로 배율. lineWidth가 0 이하면 빈 배열.</summary>
        public static double[][] Offsets(double lineWidth, double scale)
        {
            if (!(lineWidth > 0) || !(scale > 0)) return new double[0][];
            double r = lineWidth / 2 * scale;
            var o = new double[Directions][];
            for (int k = 0; k < Directions; k++)
            {
                double a = Math.PI * 2 * k / Directions;
                o[k] = new[] { Math.Round(Math.Cos(a) * r, 6), Math.Round(Math.Sin(a) * r, 6) };
            }
            return o;
        }
    }
}
