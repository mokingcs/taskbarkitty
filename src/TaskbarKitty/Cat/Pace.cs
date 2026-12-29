namespace TaskbarKitty
{
    /// <summary>How often things need looking at. Most of the time she sits or sleeps, and then she should cost next to nothing.</summary>
    public static class Pace
    {
        /// <summary>No step is longer than this, so there is no giant leap after the PC wakes up. Longer than a resting one.</summary>
        public const double LongestStep = .15;
        /// <summary>Seconds between two looks at a cat that rests. A little less than three ticks of the timer, which is never quite on time.</summary>
        public const double Resting = .09;

        /// <summary>Seconds between two looks at which windows there are, which is a lot of work. Ask every time: it changes at once when a button goes down.</summary>
        /// <param name="climbs">She may go up on windows.</param>
        /// <param name="inAir">One of the cats is about to land somewhere.</param>
        /// <param name="onWindow">One of the cats is on a window.</param>
        /// <param name="button">A mouse button is down: a window may be on the move, and she rides along.</param>
        public static double Windows(bool climbs, bool inAir, bool onWindow, bool button)
        {
            if (!climbs) return 1;                      // only to see whether something fills the screen
            return onWindow && button ? 0 : inAir ? .06 : .25;
        }
    }
}
