using System;

namespace Kardashev.Sim.Content;

/// <summary>
/// A content property left out of the content fingerprint (Kardashev.Net.ContentFingerprint) while it holds its type's
/// default value: a field added for a later age keeps the fingerprint of content that does not use it yet, so the saves
/// and replays of the earlier ages stay readable. As soon as one definition sets it, it is fingerprinted there.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class FingerprintSkipsDefaultAttribute : Attribute;

/// <summary>
/// A content property shown to the player and never read by the simulation, left out of the content fingerprint: two
/// builds that differ only there play the same match. Only for text added after the fingerprint existed; the older
/// display texts (the names) stay in it, since taking them out would change the fingerprint too.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotInFingerprintAttribute : Attribute;
