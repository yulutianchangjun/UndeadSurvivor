namespace UndeadSurvivor.Characters
{
    /// <summary>
    /// 方向键双击检测器（纯 C# 类，便于 EditMode 单测）。
    /// 四个方向各自记录上一次按下的时间：同一方向在 window 秒内再次按下判定为双击，
    /// 判定成功后清空该方向的记录（三连击只会触发一次，不会连出两次冲刺）。
    /// 时间由调用方传入（PlayerInputReader 使用 Time.unscaledTime），本类不依赖 Unity 时间。
    /// </summary>
    public sealed class DoubleTapDetector
    {
        public const int DirectionCount = 4;

        private readonly float[] _lastTapTimes = new float[DirectionCount];
        private readonly float _window;

        public DoubleTapDetector(float window = 0.28f)
        {
            _window = UnityEngine.Mathf.Max(0.05f, window);
            Reset();
        }

        /// <summary>双击判定窗口（秒）。</summary>
        public float Window => _window;

        /// <summary>
        /// 登记一次方向键按下。
        /// </summary>
        /// <param name="directionIndex">方向索引（0=上 1=左 2=下 3=右）。</param>
        /// <param name="time">按下时刻（秒）。</param>
        /// <returns>本次按下是否构成双击。</returns>
        public bool RegisterTap(int directionIndex, float time)
        {
            if (directionIndex < 0 || directionIndex >= DirectionCount)
            {
                return false;
            }

            float last = _lastTapTimes[directionIndex];
            bool isDoubleTap = last > float.NegativeInfinity && time - last <= _window && time >= last;
            _lastTapTimes[directionIndex] = isDoubleTap ? float.NegativeInfinity : time;
            return isDoubleTap;
        }

        /// <summary>清空全部记录（场景重开/暂停恢复等）。</summary>
        public void Reset()
        {
            for (int i = 0; i < DirectionCount; i++)
            {
                _lastTapTimes[i] = float.NegativeInfinity;
            }
        }
    }
}
