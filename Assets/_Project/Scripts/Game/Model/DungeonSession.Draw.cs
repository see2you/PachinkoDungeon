using System;
using PD.Core;
using PD.Core.Dungeon;
using PD.Core.Rules;

namespace PD.Game
{
    /// <summary>
    /// 던전 화면의 그리기 (HTML game.js의 drawRoomStrip, drawBallPanel, drawGauge, drawScene(DungeonSession.Scene.cs), drawParty, drawFlies, drawOverlays, drawRoulette, veil, rr, dText, dot을 글 그대로).
    /// <see cref="Canvas"/>에 적고 화면(DungeonCanvasView, 장면의 바닥과 컷인의 띠는 DungeonMeshLayer)이 그린다. 캐릭터와 적은 스프라이트(CombatStage), 컷인과 등급의 빛은 DungeonFx (U4-d3a), 나머지 이펙트는 U4-d3b.
    /// </summary>
    public sealed partial class DungeonSession
    {
        const double TAU = Math.PI * 2;

        /// <summary>
        /// HTML <c>drawDungeon()</c>에서 바탕의 그라데이션과 컷인을 뺀 것: 구슬 수를 따라가고 위 정보, 장면(<see cref="Art"/>가 있으면 drawScene 전체, 없으면 피해 글자만),
        /// 아래 덱 카드, 날아가는 구슬, 덮개.
        /// </summary>
        void Draw()
        {
            double t = DNow();
            if (Fx.Shown != Run.Balls)
            {
                double gap = Run.Balls - Fx.Shown;
                Fx.Shown += Math.Abs(gap) < 3 ? gap : Math.Sign(gap) * Math.Ceiling(Math.Abs(gap) * 0.14);
            }
            CanvasRec c = Canvas;
            c.Save();
            c.Layer(0);
            DrawRoomStrip();
            if (StageNow.NoBalls) DrawContentHead();         // 반복 던전·탑 (U5-c2)
            else
            {
                DrawBallPanel(t);
                DrawGauge(t);
            }
            if (SceneArt) DrawScene(t);
            else DrawScenePopups(t);
            DrawParty();
            DrawFlies(t);
            if (SceneArt && Effects != null) Effects.DrawCutin(c);   // 컷인은 장면 위, 위쪽 정보(y 0 ~ 200) 아래 (띠는 층 2: 스프라이트 위의 메시, 이름은 층 0)
            DrawOverlays(t);
            c.Restore();
        }

        void DText(string text, double x, double y, double size, string fill, double ow, string font = null, string align = null)
        {
            CanvasRec c = Canvas;
            c.Font = N(size) + "px " + (font ?? FontDisp);
            c.TextAlign = align ?? "center";
            if (ow != 0 && !double.IsNaN(ow))
            {
                c.LineWidth = ow;
                c.StrokeStyle = Ink;
                c.StrokeText(text, x, y);
            }
            c.FillStyle = fill;
            c.FillText(text, x, y);
        }

        void Dot(double x, double y, double r, string fill)
        {
            CanvasRec c = Canvas;
            c.BeginPath();
            c.Arc(x, y, r, 0, TAU);
            c.FillStyle = fill;
            c.Fill();
        }

        static void Rr(CanvasRec c, double x, double y, double w, double h, double r)
        {
            c.BeginPath();
            c.MoveTo(x + r, y);
            c.LineTo(x + w - r, y);
            c.QuadraticCurveTo(x + w, y, x + w, y + r);
            c.LineTo(x + w, y + h - r);
            c.QuadraticCurveTo(x + w, y + h, x + w - r, y + h);
            c.LineTo(x + r, y + h);
            c.QuadraticCurveTo(x, y + h, x, y + h - r);
            c.LineTo(x, y + r);
            c.QuadraticCurveTo(x, y, x + r, y);
            c.ClosePath();
        }

        void DrawRoomStrip()
        {
            CanvasRec c = Canvas;
            int n = Run.Rooms.Count;
            double x0 = 40, x1 = DW - 40, y = 42;
            int cur = Math.Max(0, Run.Room);
            c.LineWidth = 4;
            c.StrokeStyle = "rgba(255,243,214,.2)";
            c.BeginPath();
            c.MoveTo(x0, y);
            c.LineTo(x1, y);
            c.Stroke();
            for (int i = 0; i < n; i++)
            {
                double x = x0 + ((x1 - x0) * i) / (n - 1);
                string kind = Run.Rooms[i].Kind;
                bool done = i < Run.Cleared, here = i == cur && Run.Phase != DungeonPhase.Done;
                c.BeginPath();
                c.Arc(x, y, kind == "boss" ? 13 : 10.5, 0, TAU);
                c.FillStyle = done ? Shade : here ? Torch : kind == "mult" ? "#5a2f55" : "#3a2a52";
                c.Fill();
                c.LineWidth = 2.5;
                c.StrokeStyle = here ? Cream : Ink;
                c.Stroke();
                string mark = kind == "mult" ? "×" : kind == "elite" ? "◆" : kind == "boss" ? "★" : "";
                if (mark.Length > 0) DText(mark, x, y + (kind == "mult" ? 6 : 5), kind == "mult" ? 18 : 13, done || here ? Ink : kind == "mult" ? Rose : Dim, 0);
            }
            string k = Run.Rooms[cur].Kind;
            string name = k == "mult" ? "배수 방" : k == "elite" ? "정예 방" : k == "boss" ? "보스 방" : "일반 방";
            DText(StageNow.Label + " · " + (cur + 1) + " / " + n + "번 방 · " + name, (x0 + x1) / 2, 74, 13, Dim, 0, FontBody);
        }

        void DrawBallPanel(double t)
        {
            CanvasRec c = Canvas;
            double age = t - Fx.BumpAt, bump = age < 0.15 ? 1 + 0.14 * (1 - age / 0.15) : 1;
            c.Save();
            c.Translate(CounterX, CounterY);
            c.Scale(bump, bump);
            c.Icon("ball", 0, 0, 32);
            c.Restore();
            string count = Fmt(Fx.Shown);
            c.Font = "30px " + FontDisp;
            double countSize = JsMath.Min(30, 30 * 86 / JsMath.Max(1, c.MeasureText(count)));
            DText(count, CounterX + 23, CounterY + 12, countSize, Cream, 5, FontDisp, "left");
            double m = Run.Mult();
            SlotState sl = Run.Slot;
            bool both = sl.On && Run.RoomMult > 0, has = sl.On || Run.RoomMult > 0;
            Rr(c, BadgeX - 55, BadgeY - 28, 110, 56, 11);
            c.FillStyle = "rgba(27,18,38,.6)";
            c.Fill();
            if (has)
            {
                c.LineWidth = 2.5;
                c.StrokeStyle = both ? Torch : sl.On ? Ember : Rose;
                c.Stroke();
            }
            DText("×" + Mtxt(m), BadgeX, BadgeY + 4, 27, has ? Torch : Dim, has ? 5 : 0);
            bool capped = Run.MultRaw() > m;
            string parts = capped ? "최대 " + Mtxt(m) + "배" : both ? "슬롯 " + Mtxt(sl.Mult) + " + 방 " + Mtxt(Run.RoomMult) : sl.On ? "슬롯" : Run.RoomMult > 0 ? "배수 방" : "배수 없음";
            DText(parts, BadgeX, BadgeY + 21, 11.5, has ? Cream : Dim, 0, FontBody);
        }

        void DrawGauge(double t)
        {
            CanvasRec c = Canvas;
            double x = 28, y = 174, w = DW - 56, h = 22;
            SlotState sl = Run.Slot;
            double frac;
            string col, label;
            if (sl.Spinning)
            {
                frac = 1;
                col = Math.Floor(t * 12) % 2 != 0 ? Cream : Torch;
                label = "슬롯이 돕니다";
            }
            else if (sl.On)
            {
                frac = sl.Left / _dcfg.SlotSec;
                col = Ember;
                label = "슬롯 ×" + Mtxt(sl.Mult) + " · " + JsNum.ToFixed(sl.Left, 1) + "초";
            }
            else
            {
                frac = Run.Gauge / _dcfg.GaugeMax;
                col = Torch;
                label = "슬롯 게이지";
            }
            Rr(c, x, y, w, h, 11);
            c.FillStyle = Ink;
            c.Fill();
            if (frac > 0)
            {
                c.Save();
                Rr(c, x, y, w, h, 11);
                c.Clip();
                c.FillStyle = col;
                c.FillRect(x, y, w * frac, h);
                c.Restore();
            }
            Rr(c, x, y, w, h, 11);
            c.LineWidth = 2.5;
            c.StrokeStyle = Ink;
            c.Stroke();
            DText(label, DW / 2, y + 16, 13, Cream, 3.5, FontBody);
        }

        /// <summary>drawScene의 피해와 획득 글자 (장면의 자리 y 206 ~ 522로 잘라 낸다). 0.8초 지난 것은 지운다.</summary>
        void DrawScenePopups(double t)
        {
            CanvasRec c = Canvas;
            double top = 206, bottom = 522;
            c.Save();
            c.BeginPath();
            c.Rect(13, top, DW - 26, bottom - top);
            c.Clip();
            for (int i = Fx.Popups.Count - 1; i >= 0; i--)
            {
                Popup p = Fx.Popups[i];
                double age = t - p.T0;
                if (age > 0.8)
                {
                    Fx.Popups.RemoveAt(i);
                    continue;
                }
                c.GlobalAlpha = age > 0.5 ? 1 - (age - 0.5) / 0.3 : 1;
                DText(p.Text, JsMath.Min(DW - 40, JsMath.Max(40, p.X)), p.Y - age * 40, p.Size, p.Color, 4);
            }
            c.GlobalAlpha = 1;
            c.Restore();
        }

        string TraitShort(PartyMemberDef d)
        {
            string role;
            _view.RoleName.TryGetValue(d.Role ?? "", out role);
            return role + " +" + N(d.Enh);
        }

        void DrawParty()
        {
            CanvasRec c = Canvas;
            int n = Run.Heroes.Count;
            double slots = JsMath.Max(2, GameRules.DeckMax(_db)), w = 94, gap = (DW - 34 - slots * w) / (slots - 1), y = 534, h = 116;
            for (int i = 0; i < n; i++)
            {
                HeroUnit hr = Run.Heroes[i];
                double x = 17 + i * (w + gap);
                PartyMemberDef d = hr.Def;
                double ratio = JsMath.Max(0, hr.Hp / hr.MaxHp);
                Rr(c, x, y, w, h, 12);
                c.FillStyle = "rgba(27,18,38,.62)";
                c.Fill();
                if (!hr.Alive) continue;                 // 쓰러진 캐릭터의 자리는 빈자리 (16차 1.4)
                c.GlobalAlpha = 1;
                double fw = 31;
                c.Save();
                Rr(c, x + 5, y + 5, 30, 30, 7);
                c.Clip();
                c.FillStyle = "#2f2142";
                c.FillRect(x + 5, y + 5, 30, 30);
                c.DrawFace(d.Id, x + 5, y + 5, 30, 30);
                c.Restore();
                Rr(c, x + 5, y + 5, 30, 30, 7);
                c.LineWidth = 2;
                string gc;
                _view.GradeColor.TryGetValue(N(d.Grade), out gc);
                c.StrokeStyle = gc;
                c.Stroke();
                string name = d.Name ?? "";
                DText(name, x + 8 + fw, y + 26, JsMath.Max(9, JsMath.Min(13, Math.Floor((w - fw - 12) / JsMath.Max(1, name.Length) * 1.05))), Cream, 0, FontBody, "left");
                Rr(c, x + 8, y + 42, w - 16, 10, 5);
                c.FillStyle = Ink;
                c.Fill();
                if (ratio > 0)
                {
                    Rr(c, x + 9.5, y + 43.5, JsMath.Max(7, (w - 19) * ratio), 7, 3.5);
                    c.FillStyle = ratio > 0.5 ? "#7be0a5" : ratio > 0.25 ? Torch : Ember;
                    c.Fill();
                }
                DText(hr.Alive ? FmtS(Math.Ceiling(hr.Hp)) + " / " + FmtS(hr.MaxHp) : "쓰러짐", x + w / 2, y + 70, 11.5, Dim, 0, FontBody);
                DText(TraitShort(d), x + w / 2, y + 90, 12.5, Dim, 0);
                SkillState s3 = null;
                foreach (SkillState k in hr.Skills)
                    if (k.Def.Kind == 3 && k.Def.Trigger == "cooldown") { s3 = k; break; }
                if (s3 != null)
                {
                    double q = JsMath.Max(0, JsMath.Min(1, 1 - s3.Left / s3.Def.TriggerValue));
                    Rr(c, x + 8, y + 99, w - 16, 7, 3.5);
                    c.FillStyle = Ink;
                    c.Fill();
                    if (q > 0)
                    {
                        Rr(c, x + 9.5, y + 100.5, JsMath.Max(4, (w - 19) * q), 4, 2);
                        c.FillStyle = q >= 1 ? Rose : "#b79af0";
                        c.Fill();
                    }
                }
                c.GlobalAlpha = 1;
            }
        }

        void Veil(double alpha)
        {
            Canvas.FillStyle = "rgba(19,12,30," + N(alpha) + ")";
            Canvas.FillRect(13, 13, DW - 26, DH - 26);
        }

        void DrawRoulette(double t)
        {
            CanvasRec c = Canvas;
            int n = _dcfg.RouletteSegs.Count;
            double a = TAU / n, cx = DW / 2, cy = 352, rad = 128;
            bool spinning = Run.Phase == DungeonPhase.Roulette;
            double p = spinning ? JsMath.Min(1, 1 - Run.PhaseT / _dcfg.RouletteSpinSec) : 1, e = 1 - JsMath.Pow(1 - p, 3);
            RouletteResult rl = Run.Roulette;
            double final = -Math.PI / 2 - (rl.Idx + 0.5) * a, ang = final - (1 - e) * TAU * 4;
            Veil(0.84);
            if (AutoNote == null) DText(spinning ? "클리어 룰렛" : "던전 종료", cx, 191, 32, Cream, 7);
            c.UniformBegin(cx, cy);                    // 유니티: 바퀴(칸, 칸의 글, 테, 가운데, 바늘)는 가로세로 같은 배율로 (둥글게. 고칠 것 4)
            for (int i = 0; i < n; i++)
            {
                bool hit = !spinning && i == rl.Idx;
                c.BeginPath();
                c.MoveTo(cx, cy);
                c.Arc(cx, cy, rad, ang + i * a, ang + (i + 1) * a);
                c.ClosePath();
                c.FillStyle = hit ? Torch : i % 2 != 0 ? "#4a2f6e" : "#62408c";
                c.Fill();
                c.LineWidth = 2;
                c.StrokeStyle = Ink;
                c.Stroke();
                double mid = ang + (i + 0.5) * a;
                bool big = _dcfg.RouletteSegs[i] >= 4;
                DText("×" + Mtxt(_dcfg.RouletteSegs[i]), cx + JsMath.Cos(mid) * rad * 0.7, cy + JsMath.Sin(mid) * rad * 0.7 + 7, big ? 21 : 18, hit ? Ink : big ? Torch : Cream, hit ? 0 : 4);
            }
            c.BeginPath();
            c.Arc(cx, cy, rad + 4, 0, TAU);
            c.LineWidth = 9;
            c.StrokeStyle = Ink;
            c.Stroke();
            c.BeginPath();
            c.Arc(cx, cy, rad + 4, 0, TAU);
            c.LineWidth = 5;
            c.StrokeStyle = Stone;
            c.Stroke();
            c.BeginPath();
            c.Arc(cx, cy, 15, 0, TAU);
            c.FillStyle = Torch;
            c.Fill();
            c.LineWidth = 2.5;
            c.StrokeStyle = Ink;
            c.Stroke();
            c.BeginPath();
            c.MoveTo(cx - 13, cy - rad - 20);
            c.LineTo(cx + 13, cy - rad - 20);
            c.LineTo(cx, cy - rad + 6);
            c.ClosePath();
            c.FillStyle = Ember;
            c.Fill();
            c.LineWidth = 2.5;
            c.StrokeStyle = Ink;
            c.Stroke();
            c.UniformEnd();
            if (spinning)
            {
                double seg = ((Math.Floor((-Math.PI / 2 - ang) / a) % n) + n) % n;   // 바늘 아래를 지나는 칸이 바뀔 때마다 딸깍 (소리는 아직 없다)
                if (seg != Fx.LastSeg) Fx.LastSeg = seg;
                DText("모은 구슬 " + Fmt(rl.Before) + "개에 곱합니다", cx, 536, 14, Cream, 0, FontBody);
            }
            else
            {
                DText(Fmt(rl.Before) + " × " + Mtxt(rl.Mult), cx, 530, 24, Cream, 5);
                DText("구슬 " + Fmt(Fx.Shown), cx, 584, 44, Torch, 8);
            }
        }

        void DrawOverlays(double t)
        {
            if (Run.Phase == DungeonPhase.Done && PopOpen) return;   // 종료 팝업에 제목과 결과가 있다
            CanvasRec c = Canvas;
            // 방과 슬롯 알림
            if (Fx.Banner != null && t - Fx.Banner.T0 < 1.1 && Run.Phase != DungeonPhase.Done && Run.Phase != DungeonPhase.Roulette)
            {
                double age = t - Fx.Banner.T0, k = JsMath.Min(1, age / 0.16), sc = 0.6 + 0.4 * k + 0.15 * JsMath.Sin(k * Math.PI);
                c.Save();
                c.Translate(DW / 2, 264);
                c.Scale(sc, sc);
                c.GlobalAlpha = age > 0.85 ? 1 - (age - 0.85) / 0.25 : 1;
                bool sub = !string.IsNullOrEmpty(Fx.Banner.Sub);
                DText(Fx.Banner.Title, 0, 0, 36, sub ? Cream : Fx.Banner.Color, 8);
                if (sub) DText(Fx.Banner.Sub, 0, 38, 26, Fx.Banner.Color, 7);
                c.Restore();
                c.GlobalAlpha = 1;
            }
            // 배수가 합쳐지는 연출
            if (Fx.Merge != null && t - Fx.Merge.T0 < 1.4)
            {
                double age = t - Fx.Merge.T0;
                Merge mg = Fx.Merge;
                if (age < 0.5)
                {
                    double p = age / 0.5, e = p * p;
                    double ax = 120 + (BadgeX - 120) * e, ay = 260 + (BadgeY - 260) * e, bx = DW - 60 + (BadgeX - DW + 60) * e, by = 260 + (BadgeY - 260) * e;
                    Dot(ax, ay, 25, Ember);
                    c.LineWidth = 3;
                    c.StrokeStyle = Ink;
                    c.Stroke();
                    DText("×" + Mtxt(mg.A), ax, ay + 7, 19, Ink, 0);
                    Dot(bx, by, 25, Rose);
                    c.LineWidth = 3;
                    c.StrokeStyle = Ink;
                    c.Stroke();
                    DText("×" + Mtxt(mg.B), bx, by + 7, 19, Ink, 0);
                }
                else
                {
                    double p = JsMath.Min(1, (age - 0.5) / 0.9), fade = 1 - p;
                    c.BeginPath();
                    c.Arc(BadgeX, BadgeY, 30 + p * 70, 0, TAU);
                    c.LineWidth = 6 * fade + 1;
                    c.StrokeStyle = "rgba(255,200,58," + JsNum.ToFixed(fade, 2) + ")";
                    c.Stroke();
                    c.GlobalAlpha = fade;
                    DText(Mtxt(mg.A) + " + " + Mtxt(mg.B) + " = ×" + Mtxt(mg.A + mg.B), DW / 2, 236, 30, Torch, 8);
                    c.GlobalAlpha = 1;
                }
            }
            // 슬롯이 도는 동안
            if (Run.Slot.Spinning)
            {
                double el = _dcfg.SlotSpinSec - Run.Slot.SpinLeft;
                double[] stops = { 0.45, 0.68, 0.9 };
                c.FillStyle = "rgba(19,12,30,.62)";
                c.FillRect(13, 206, DW - 26, 316);
                DText("슬롯", DW / 2, 290, 30, Cream, 7);
                for (int i = 0; i < 3; i++)
                {
                    double x = DW / 2 + (i - 1) * 84;
                    bool done = el >= stops[i] * _dcfg.SlotSpinSec;
                    Rr(c, x - 36, 310, 72, 84, 12);
                    c.FillStyle = done ? Torch : "#2f2142";
                    c.Fill();
                    c.LineWidth = 3;
                    c.StrokeStyle = Ink;
                    c.Stroke();
                    int cnt = _dcfg.MultTable.Count;
                    double v = done ? Run.Slot.Mult : _dcfg.MultTable[(int)((Math.Floor(t * 18) + i * 3) % cnt)].Value;
                    DText("×" + Mtxt(v), x, 364, 28, done ? Ink : Torch, 0);
                }
            }
            if (Run.Roulette != null) DrawRoulette(t);
            else if (Run.Phase == DungeonPhase.Done && StageNow.NoBalls)
            {
                Veil(0.8);
                DText(LastRun != null && LastRun.Ended == "clear" ? StageNow.Label + " 클리어" : "던전 종료", DW / 2, 330, 32, Cream, 8);
            }
            else if (Run.Phase == DungeonPhase.Done)
            {
                Veil(0.8);
                DText(AutoNote != null ? StageNow.Label + " 클리어" : "던전 종료", DW / 2, 300, 40, Cream, 8);
                c.Icon("ball", DW / 2 - 62, 366, 40);
                DText(Fmt(Fx.Shown), DW / 2 - 34, 382, 46, Torch, 8, FontDisp, "left");
            }
        }

        void DrawFlies(double t)
        {
            for (int i = Fx.Flies.Count - 1; i >= 0; i--)
            {
                Fly f = Fx.Flies[i];
                double p = (t - f.T0) / f.Dur;
                if (p < 0) continue;
                if (p >= 1)
                {
                    Fx.Flies.RemoveAt(i);
                    Fx.BumpAt = t;
                    continue;
                }
                double e = p * p, x = f.X0 + (CounterX - f.X0) * e, y = f.Y0 + (CounterY - f.Y0) * e - JsMath.Sin(p * Math.PI) * 46;
                Canvas.Icon("ball", x, y, 14);
            }
        }
    }
}
