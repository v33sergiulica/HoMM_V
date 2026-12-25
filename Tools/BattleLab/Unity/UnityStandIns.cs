using System;
using System.Collections.Generic;

// The few types that the battle rules use from Unity, or from game scripts that need Unity.
// Every version of the AI shares this assembly.

namespace UnityEngine
{
    public struct Vector2Int : IEquatable<Vector2Int>
    {
        public int x, y;

        public Vector2Int(int x, int y)
        {
            this.x = x;
            this.y = y;
        }

        public static Vector2Int zero => new Vector2Int(0, 0);
        public static Vector2Int up => new Vector2Int(0, 1);
        public static Vector2Int down => new Vector2Int(0, -1);
        public static Vector2Int right => new Vector2Int(1, 0);
        public static Vector2Int left => new Vector2Int(-1, 0);

        public static float Distance(Vector2Int a, Vector2Int b)
        {
            float dx = a.x - b.x, dy = a.y - b.y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        public static Vector2Int operator +(Vector2Int a, Vector2Int b) => new Vector2Int(a.x + b.x, a.y + b.y);
        public static Vector2Int operator -(Vector2Int a, Vector2Int b) => new Vector2Int(a.x - b.x, a.y - b.y);
        public static Vector2Int operator *(Vector2Int a, int b) => new Vector2Int(a.x * b, a.y * b);
        public static bool operator ==(Vector2Int a, Vector2Int b) => a.x == b.x && a.y == b.y;
        public static bool operator !=(Vector2Int a, Vector2Int b) => !(a == b);

        public bool Equals(Vector2Int other) => this == other;
        public override bool Equals(object other) => other is Vector2Int v && v == this;
        public override int GetHashCode() => (x * 73856093) ^ (y * 83492791);
        public override string ToString() => $"({x}, {y})";
    }

    public static class Mathf
    {
        public const float Infinity = float.PositiveInfinity;

        public static int Abs(int v) => Math.Abs(v);
        public static float Abs(float v) => Math.Abs(v);
        public static int Min(int a, int b) => a < b ? a : b;
        public static float Min(float a, float b) => a < b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
        public static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float Pow(float a, float b) => (float)Math.Pow(a, b);
        public static float Sqrt(float v) => (float)Math.Sqrt(v);
        public static float Log(float value) => (float)Math.Log(value);
        public static float Exp(float value) => (float)Math.Exp(value);
        public static float Log10(float v) => (float)Math.Log10(v);
        public static float Round(float v) => (float)Math.Round(v);
        public static float Floor(float v) => (float)Math.Floor(v);
        public static float Ceil(float v) => (float)Math.Ceiling(v);
        public static int FloorToInt(float v) => (int)Math.Floor(v);
        public static int CeilToInt(float v) => (int)Math.Ceiling(v);
        public static int RoundToInt(float v) => (int)Math.Round(v);
        public static bool Approximately(float a, float b) => Math.Abs(b - a) < Math.Max(1E-06f * Math.Max(Math.Abs(a), Math.Abs(b)), float.Epsilon * 8f);
    }

    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogWarning(object message) { }
        public static void LogError(object message) => Console.Error.WriteLine(message);
    }
}

namespace HommClone.Creatures
{
    public class CreatureData
    {
        public int AIValue;
    }

    public class CreatureStack { }

    public static class ActiveStatusEffect
    {
        public const float TimeTolerance = 0.0005f;
    }
}

namespace HommClone.Grid
{
    public class GridManager
    {
        public Dictionary<UnityEngine.Vector2Int, List<UnityEngine.Vector2Int>> GetReachableTiles(UnityEngine.Vector2Int start, int range, bool flies, bool isLarge) => null;
    }
}

namespace HommClone.Turns
{
    public interface ITimelineParticipant { }
}
