using System;

namespace PD.Game
{
    /// <summary>
    /// 저장을 쓰는 때 (HTML game.js의 <c>touchSave</c>, <c>flushSave</c>와 매 프레임의 확인):
    /// <list type="bullet">
    /// <item>뽑기, 강화, 덱, 스테이지 클리어처럼 그 자리에서 바로 쓰는 것은 <see cref="Flush"/> (HTML <c>flushSave()</c>).</item>
    /// <item>핀볼에서 들어오는 재화처럼 자주 바뀌는 것은 <see cref="Touch"/>만 하고 <see cref="Tick"/>이 1초에 한 번 쓴다 (<c>if (saveDirty &amp;&amp; now - lastSaveAt &gt; 1000) flushSave()</c>).</item>
    /// <item>화면을 떠날 때(HTML <c>pagehide</c>, <c>visibilitychange</c>로 숨을 때)는 <see cref="FlushIfDirty"/>. 유니티는 앱이 뒤로 갈 때와 꺼질 때.</item>
    /// </list>
    /// 시각은 밀리초로 받는다 (HTML <c>performance.now()</c>: 켠 뒤로 흐른 시간). 쓰기에 실패하면 HTML처럼 멈추지 않고 <see cref="StorageOk"/>를 내린다.
    /// UnityEngine을 쓰지 않는다.
    /// </summary>
    public sealed class SaveClock
    {
        /// <summary>자주 바뀌는 것을 모아 쓰는 간격 (HTML의 1000).</summary>
        public const double IntervalMs = 1000;

        readonly Action _write;

        public SaveClock(Action write)
        {
            if (write == null) throw new ArgumentNullException("write");
            _write = write;
        }

        /// <summary>아직 쓰지 않은 바뀐 것이 있는가 (HTML <c>saveDirty</c>).</summary>
        public bool Dirty { get; private set; }

        /// <summary>마지막으로 쓴 시각 (HTML <c>lastSaveAt</c>, 처음은 0).</summary>
        public double LastSaveAt { get; private set; }

        /// <summary>쓰기가 실패한 적이 없는가 (HTML <c>storageOk</c>).</summary>
        public bool StorageOk { get; private set; } = true;

        /// <summary>마지막 쓰기 실패 (없으면 null). 화면 쪽이 기록에 남긴다.</summary>
        public Exception LastError { get; private set; }

        /// <summary>쓴 번 수.</summary>
        public int Writes { get; private set; }

        /// <summary>바뀐 것이 있다고 적는다 (HTML <c>touchSave()</c>).</summary>
        public void Touch()
        {
            Dirty = true;
        }

        /// <summary>지금 쓴다 (HTML <c>flushSave()</c>).</summary>
        public void Flush(double nowMs)
        {
            Dirty = false;
            LastSaveAt = nowMs;
            try
            {
                _write();
                Writes++;
            }
            catch (Exception e)
            {
                StorageOk = false;
                LastError = e;
            }
        }

        /// <summary>매 프레임: 바뀐 것이 있고 마지막 쓰기에서 1초가 넘었으면 쓴다. 썼으면 참.</summary>
        public bool Tick(double nowMs)
        {
            if (!(Dirty && nowMs - LastSaveAt > IntervalMs)) return false;
            Flush(nowMs);
            return true;
        }

        /// <summary>화면을 떠날 때: 바뀐 것이 있으면 쓴다. 썼으면 참.</summary>
        public bool FlushIfDirty(double nowMs)
        {
            if (!Dirty) return false;
            Flush(nowMs);
            return true;
        }
    }
}
