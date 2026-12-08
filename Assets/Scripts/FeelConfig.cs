// The movement feel of a build, in one place.
//
// The workflow overwrites this file before a build, so one commit can produce two APKs that differ
// only in these constants: "ours" (gravity 18, the snappy feel the game shipped with) and "video"
// (gravity 9.8, the feel of the tutorial he is comparing against). Committed with the "ours" values
// so a local editor build and a plain push both build exactly what he already has.
//
// Nothing else in the game reads these except FpsGame's Gravity constant and the build's app id.
public static class FeelConfig
{
    public const float Gravity = 18f;
    // a test build must never replace the copy on the phone: a variant suffix gives it its own package
    // id, so it installs next to BLACKOUT instead of over it
    public const string Variant = "hands";
}
