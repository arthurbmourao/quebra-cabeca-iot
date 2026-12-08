namespace IoTLab
{
    /// <summary>
    /// Steadies the choice of the pin a cable is about to plug into, for people whose hand shakes. A shaking hand makes the nearest pin
    /// jump between two neighbors, so the green marker flickers and the plug can end up in the wrong one.
    /// The stabilizer keeps the pin that is already chosen, and only moves to a different one after the pointer has stayed nearest to
    /// the new pin for a short time (<see cref="SwitchDelay"/>). Choosing the first pin is immediate, and so is losing the pin when the
    /// pointer leaves it, so the cable still answers at once when it is moved around.
    /// It knows nothing about cables. It only sees which point is nearest and what time it is, so it can be tested without a scene.
    /// </summary>
    public sealed class TargetStabilizer
    {
        private ConnectionTarget stable;
        private bool hasStable;
        private ConnectionTarget pending;
        private bool hasPending;
        private float pendingSince;

        /// <summary>
        /// How long the pointer has to stay nearest to another pin before the choice moves to it, in seconds.
        /// Zero turns the help off: the nearest pin is always the chosen one.
        /// </summary>
        public float SwitchDelay { get; set; }

        /// <summary>The pin the pointer is moving toward, when it is not the chosen one yet. False when there is no switch in progress.</summary>
        public bool IsSwitchPending => hasPending;

        /// <summary>How far the switch has come, from 0 to 1. It is 1 at the moment the choice moves.</summary>
        public float PendingProgress(float now)
        {
            if (!hasPending || SwitchDelay <= 0f) return 0f;
            float progress = (now - pendingSince) / SwitchDelay;
            return progress < 0f ? 0f : progress > 1f ? 1f : progress;
        }

        /// <summary>Forgets everything. Called when a plug is picked up.</summary>
        public void Reset()
        {
            hasStable = false;
            hasPending = false;
            stable = default;
            pending = default;
        }

        /// <summary>
        /// Takes the nearest pin of this moment and says which pin is chosen.
        /// </summary>
        /// <param name="found">False when the pointer is not near any pin.</param>
        /// <param name="nearest">The nearest pin. Ignored when <paramref name="found"/> is false.</param>
        /// <param name="now">The time, in seconds. Only the differences between calls matter.</param>
        /// <param name="chosen">The chosen pin. Empty when the function returns false.</param>
        /// <returns>False when no pin is chosen.</returns>
        public bool Update(bool found, ConnectionTarget nearest, float now, out ConnectionTarget chosen)
        {
            if (!found)
            {
                // Leaving the pin is not delayed: the preview must follow the plug when it is carried away.
                Reset();
                chosen = default;
                return false;
            }

            bool sameAsChosen = hasStable && nearest.PointKey == stable.PointKey;
            if (!hasStable || SwitchDelay <= 0f || sameAsChosen)
            {
                // The first pin, or the same one again (its position may have changed), or the help is off.
                stable = nearest;
                hasStable = true;
                hasPending = false;
                chosen = stable;
                return true;
            }

            // The pointer is nearest to a different pin than the chosen one.
            if (!hasPending || pending.PointKey != nearest.PointKey)
            {
                pending = nearest;
                hasPending = true;
                pendingSince = now;
            }

            if (now - pendingSince >= SwitchDelay)
            {
                stable = nearest;
                hasPending = false;
            }

            chosen = stable;
            return true;
        }
    }
}
