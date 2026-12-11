using System.IO;
using System.Text;

namespace Kardashev.Client.Match;

/// <summary>
/// The history kept in a save (<see cref="Kardashev.Net.Replays.SaveGame.ClientState"/>): a match resumed from a snapshot of
/// its state replays no event, so its end screen would only chart what came after the reload without it.
/// </summary>
public sealed partial class MatchStats
{
    /// <summary>Bump on any change below; a save of another version only loses its charts.</summary>
    private const int SaveVersion = 1;

    public byte[] Save()
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(SaveVersion);
            w.Write(_samples.Length);
            foreach (var list in _samples)
            {
                w.Write(list.Count);
                foreach (var s in list)
                {
                    w.Write(s.Second); w.Write(s.Food); w.Write(s.Materials); w.Write(s.Credits); w.Write(s.Gathered);
                    w.Write(s.Population); w.Write(s.Army); w.Write(s.Buildings); w.Write(s.EnergyProduced); w.Write(s.CleanPercent);
                    w.Write(s.EmittedDeg); w.Write(s.Responsibility); w.Write(s.Cohesion); w.Write(s.Kardashev);
                    w.Write(s.Kills); w.Write(s.Losses); w.Write(s.Flux); w.Write(s.SunPercent); w.Write(s.Stars);
                }
            }
            w.Write(_climate.Count);
            foreach (var (second, degrees) in _climate) { w.Write(second); w.Write(degrees); }
            w.Write(_moments.Count);
            foreach (var m in _moments) { w.Write(m.Second); w.Write((byte)m.Kind); w.Write(m.Player); w.Write(m.Label); }
            w.Write(_choices.Count);
            foreach (var c in _choices) { w.Write(c.Second); w.Write(c.Player); w.Write(c.Name); w.Write((byte)c.Tag); }
            foreach (bool attacked in _attacked) w.Write(attacked);
            foreach (var lost in _lostMaps)
            {
                w.Write(lost.Count);
                foreach (int map in lost) w.Write(map);
            }
            w.Write(_lastSecond);
            w.Write(_finalSampled);
        }
        return ms.ToArray();
    }

    /// <summary>
    /// Takes back the history of a save, made at the tick the simulation stands at now. False, with the history left empty,
    /// when it is of another version or damaged: only the charts before the reload are lost.
    /// </summary>
    public bool Load(byte[] data)
    {
        Clear();
        try
        {
            using var r = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
            if (r.ReadInt32() != SaveVersion || r.ReadInt32() != _samples.Length) return false;
            foreach (var list in _samples)
            {
                int n = Count(r, 8);
                for (int i = 0; i < n; i++)
                    list.Add(new StatSample(r.ReadInt32(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble(),
                        r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(),
                        r.ReadDouble(), r.ReadInt32(), r.ReadDouble(), r.ReadDouble(),
                        r.ReadInt32(), r.ReadInt32(), r.ReadDouble(), r.ReadInt32(), r.ReadInt32()));
            }
            int count = Count(r, 12);
            for (int i = 0; i < count; i++) _climate.Add((r.ReadInt32(), r.ReadDouble()));
            count = Count(r, 10);
            for (int i = 0; i < count; i++) _moments.Add(new MatchMoment(r.ReadInt32(), Defined<MomentKind>(r.ReadByte()), Player(r.ReadInt32(), true), r.ReadString()));
            count = Count(r, 10);
            for (int i = 0; i < count; i++) _choices.Add(new EthicsChoice(r.ReadInt32(), Player(r.ReadInt32(), false), r.ReadString(), Defined<Kardashev.Sim.Content.EthicsTag>(r.ReadByte())));
            for (int p = 0; p < _attacked.Length; p++) _attacked[p] = r.ReadBoolean();
            foreach (var lost in _lostMaps)
            {
                int n = Count(r, 4);
                for (int i = 0; i < n; i++) lost.Add(InRange(r.ReadInt32(), 0, _sim.Theatres.Count));
            }
            _lastSecond = r.ReadInt32();
            _finalSampled = r.ReadBoolean();
            return true;
        }
        catch (System.Exception e) when (e is EndOfStreamException or InvalidDataException or IOException or System.FormatException)
        {
            Clear();
            return false;
        }
    }

    // The end screen indexes players and maps with these: a damaged save must not reach it with values out of range.
    private static T Defined<T>(byte value) where T : struct, System.Enum =>
        System.Enum.IsDefined(typeof(T), (T)System.Enum.ToObject(typeof(T), value)) ? (T)System.Enum.ToObject(typeof(T), value) : throw new InvalidDataException($"Bad {typeof(T).Name}.");

    private int Player(int value, bool noneAllowed) => InRange(value, noneAllowed ? -1 : 0, _samples.Length);

    private static int InRange(int value, int min, int maxExclusive) =>
        value >= min && value < maxExclusive ? value : throw new InvalidDataException($"Value {value} out of range.");

    private static int Count(BinaryReader r, int minBytesEach)
    {
        int n = r.ReadInt32();
        return n >= 0 && n <= (r.BaseStream.Length - r.BaseStream.Position) / minBytesEach ? n : throw new InvalidDataException("Bad count.");
    }

    private void Clear()
    {
        foreach (var list in _samples) list.Clear();
        _climate.Clear();
        _moments.Clear();
        _choices.Clear();
        System.Array.Clear(_attacked);
        foreach (var lost in _lostMaps) lost.Clear();
        _lastSecond = -1;
        _finalSampled = false;
    }
}
