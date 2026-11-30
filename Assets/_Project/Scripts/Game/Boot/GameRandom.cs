using System;
using PD.Core;

namespace PD.Game
{
    /// <summary>
    /// 게임이 규칙에 넘기는 난수 (HTML은 <c>Math.random</c> 하나를 쓴다. 씨앗이 없어 HTML과 같은 수열일 필요는 없다).
    /// .NET의 <see cref="System.Random"/>을 감쌌다. 씨앗은 켤 때의 시각에서 (테스트는 <see cref="Lcg"/>를 넘긴다).
    /// </summary>
    public sealed class GameRandom : IRandom
    {
        readonly Random _r;

        public GameRandom(int seed)
        {
            _r = new Random(seed);
        }

        /// <summary>켤 때마다 다른 씨앗.</summary>
        public static GameRandom FromClock()
        {
            long t = DateTime.UtcNow.Ticks;
            return new GameRandom(unchecked((int)t ^ (int)(t >> 32) ^ Environment.TickCount));
        }

        public double Next()
        {
            return _r.NextDouble();
        }
    }
}
