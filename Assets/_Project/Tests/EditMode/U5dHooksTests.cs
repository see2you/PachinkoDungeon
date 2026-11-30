using System;
using System.IO;
using NUnit.Framework;
using PD.Core;
using PD.Core.Content;
using PD.Data;
using PD.Game;

namespace PD.Tests
{
    /// <summary>
    /// U5-d: 게임 곳곳에서 지속 콘텐츠를 세는 창구(<see cref="ContentHooks"/>)와 게임마다 하나인 <see cref="ContentGame"/>.
    /// 규칙 자체는 U5-a(HTML과 같은 결과), 여기서는 켠 게임에 이어지는지만 본다.
    /// </summary>
    public class U5dHooksTests
    {
        static GameSession Boot()
        {
            string dir = Path.Combine(Path.GetTempPath(), "pd_u5d_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            TableBundle app = TableBundle.FromDirectory(TestPaths.DataDir, Path.Combine(TestPaths.ProjectRoot, "Assets", "_Project", "Config", "tables_manifest.json"));
            BootResult r = GameBoot.Start(new BootInput { App = app, SaveDir = dir, AppVersion = "1.0", Rand = new Lcg(5) }, 0);
            Assert.IsTrue(r.Ok);
            return r.Session;
        }

        [Test]
        public void HooksCountIntoTheSave()
        {
            ContentGame.Reset();
            GameSession s = Boot();
            Assert.IsNull(s.Save.Cc);                                    // 새 저장에는 cc가 없다
            ContentLobby c = ContentGame.Of(s);
            Assert.IsNotNull(c);
            Assert.AreSame(c, ContentGame.Of(s));                        // 게임마다 하나
            Assert.IsNotNull(s.Save.Cc);                                 // 켤 때 norm·touch
            Assert.IsTrue(s.Saver.Dirty);
            c.DailyCheck(true);                                          // 오늘의 미션을 연다 (로그인 하나)
            Assert.IsTrue(ContentHooks.Mission(s, "ball_shot", 5));
            Assert.IsFalse(ContentHooks.Mission(s, "zzz", 5));
            ContentHooks.Achieve(s, "ach_ball_shot", 5);
            JsNode cc = s.Save.Cc;
            Assert.AreEqual(5, cc.Get("ms").Get("prog").Get("msd_ball_shot").ToNumber());
            Assert.AreEqual(5, cc.Get("ms").Get("prog").Get("msw_ball_shot").ToNumber());   // 2-10 전에는 주간의 탑 대신 구슬 미션 (MS-4)
            Assert.AreEqual(5, cc.Get("ach_cnt").Get("ach_ball_shot").ToNumber());

            var w = new SaveWallet(s.Db, s.Save, s.Rand);
            ContentHooks.Pinball(s, w);
            w.Mission("ball_shot", 2);
            w.Achieve("ach_fever", 1);
            Assert.AreEqual(7, cc.Get("ms").Get("prog").Get("msd_ball_shot").ToNumber());
            Assert.AreEqual(1, cc.Get("ach_cnt").Get("ach_fever").ToNumber());

            Func<double, double> jp = ContentHooks.Jackpot(s);
            Assert.IsNotNull(jp);
            double m = jp(1);
            Assert.IsTrue(m == 0 || m == ContentRules.JpCfg(c.Db).Mult);
            ContentGame.Reset();
        }

        [Test]
        public void NothingBeforeBoot()
        {
            ContentGame.Reset();
            Assert.IsNull(ContentGame.Of(null));
            Assert.IsFalse(ContentHooks.Mission(null, "ball_shot", 1));
            ContentHooks.Achieve(null, "ach_ball_shot", 1);
            Assert.IsNull(ContentHooks.Jackpot(null));
        }
    }
}
