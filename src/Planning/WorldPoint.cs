namespace PhoenixBreach.Planning
{
    /// <summary>A world-space destination with no dependency on native geometry.</summary>
    public readonly struct WorldPoint
    {
        public WorldPoint(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float X { get; }
        public float Y { get; }
        public float Z { get; }

        public bool IsFinite => IsFiniteCoordinate(X) && IsFiniteCoordinate(Y) && IsFiniteCoordinate(Z);

        private static bool IsFiniteCoordinate(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
