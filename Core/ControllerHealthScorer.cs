using System;

namespace GamepadTesterOffline.Core
{
    /// <summary>
    /// Computes an objective 0..100 hardware health score from resting drift,
    /// stick circularity error, switch chatter bounces, and USB/BT polling drops.
    /// </summary>
    public static class ControllerHealthScorer
    {
        public static int ComputeHealthScore(
            double leftCircErrPct, int leftCoveragePct,
            double rightCircErrPct, int rightCoveragePct,
            float leftDrift, float rightDrift,
            int chatterCount, int pollingDrops)
        {
            double score = 100.0;

            float maxDrift = Math.Max(leftDrift, rightDrift);
            if (maxDrift > 0.045f)
            {
                double driftPenalty = Math.Min(28.0, (maxDrift - 0.045f) * 165.0);
                score -= driftPenalty;
            }

            double errSum = 0.0;
            int errSides = 0;
            if (leftCoveragePct >= 15) { errSum += leftCircErrPct; errSides++; }
            if (rightCoveragePct >= 15) { errSum += rightCircErrPct; errSides++; }
            if (errSides > 0)
            {
                double avgErr = errSum / errSides;
                if (avgErr > 5.5)
                {
                    double circPenalty = Math.Min(24.0, (avgErr - 5.5) * 1.45);
                    score -= circPenalty;
                }
            }

            if (chatterCount > 0)
                score -= Math.Min(22.0, chatterCount * 4.0);

            if (pollingDrops > 2)
                score -= Math.Min(15.0, (pollingDrops - 2) * 2.0);

            int rounded = (int)Math.Round(score);
            if (rounded < 0) return 0;
            if (rounded > 100) return 100;
            return rounded;
        }

        public static string GetGradeLabel(int score)
        {
            if (score >= 95) return "A+";
            if (score >= 85) return "A";
            if (score >= 70) return "B";
            if (score >= 50) return "C";
            return "FAIL";
        }
    }
}
