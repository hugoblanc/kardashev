using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Kardashev.Sim.Content;
using Kardashev.Sim.Math;

namespace Kardashev.Net;

/// <summary>
/// SHA-256 of every public value of a <see cref="GameContent"/>, walked by reflection so that a
/// new field in a definition is covered without touching this code. Two machines with different
/// content would desync, so the lobby refuses them up front. Two marks keep the fingerprint of older content when a
/// field is added: <see cref="FingerprintSkipsDefaultAttribute"/> and <see cref="NotInFingerprintAttribute"/>.
/// </summary>
public static class ContentFingerprint
{
    public static string Compute(GameContent content)
    {
        var bytes = Encoding.UTF8.GetBytes(Describe(content));
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    /// <summary>The canonical text that is hashed, useful to diff two contents by eye.</summary>
    public static string Describe(GameContent content)
    {
        var sb = new StringBuilder();
        Append(sb, content, 0);
        // Starting points build the tick 0 state: two builds that differ there would desync at once.
        Append(sb, Kardashev.Sim.Scenarios.ScenarioCatalog.All, 0);
        return sb.ToString();
    }

    private static void Append(StringBuilder sb, object? value, int depth)
    {
        if (depth > 16) throw new InvalidOperationException("Content graph too deep (cycle?).");
        switch (value)
        {
            case null: sb.Append("null"); return;
            case string s: sb.Append('"').Append(s).Append('"'); return;
            case Fix f: sb.Append(f.Raw.ToString(CultureInfo.InvariantCulture)).Append('f'); return;
            case FixVec2 v: sb.Append('(').Append(v.X.Raw).Append(',').Append(v.Y.Raw).Append(')'); return;
            case Enum e: sb.Append(Convert.ToInt64(e, CultureInfo.InvariantCulture)); return;
            case var p when p.GetType().IsPrimitive: sb.Append(Convert.ToString(p, CultureInfo.InvariantCulture)); return;
            case IEnumerable list:
                sb.Append('[');
                foreach (var item in list) { Append(sb, item, depth + 1); sb.Append(';'); }
                sb.Append(']');
                return;
        }
        var props = value.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetIndexParameters().Length == 0 && p.CanRead)
            .OrderBy(p => p.Name, StringComparer.Ordinal);
        sb.Append('{');
        foreach (var p in props)
        {
            if (p.IsDefined(typeof(NotInFingerprintAttribute))) continue;
            object? v = p.GetValue(value);
            if (p.IsDefined(typeof(FingerprintSkipsDefaultAttribute)) && IsDefault(v, p.PropertyType)) continue;
            sb.Append(p.Name).Append('=');
            Append(sb, v, depth + 1);
            sb.Append(';');
        }
        sb.Append('}');
    }

    private static bool IsDefault(object? value, Type type) =>
        value == null || type.IsValueType && value.Equals(Activator.CreateInstance(type));
}
