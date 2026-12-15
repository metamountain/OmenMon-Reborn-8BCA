  //\\   OmenMon: Hardware Monitoring & Control Utility
 //  \\  Copyright © 2023 Piotr Szczepański * License: GPL3
     //  https://omenmon.github.io/

using System.Reflection;

// Project version metadata is set dynamically.
// These are just the defaults used for local builds. In CI the AddVersion
// target in OmenMon.csproj rewrites this file: AssemblyVersion is stamped
// with only the first three segments (X.Y.Z, .NET pads to X.Y.Z.0 — kept
// stable to avoid breaking assembly binding), while AssemblyFileVersion
// gets the full four segments including BUILD_NUMBER (auto-incremented by
// .github/workflows/build_bump.yml), so shipped binaries appear as
// X.Y.Z.<build#> in File Explorer / Get-FileHash properties.
// The "-8bca" suffix marks this fork. Library/Update.cs checks this fork's own release
// feed and offers a release only when its tag is numerically newer AND carries the same
// suffix, so a fork release must be tagged "vX.Y.Z-8bca" with a higher X.Y.Z than this.
[assembly: AssemblyVersion("1.4.14.0")]
[assembly: AssemblyFileVersion("1.4.14.0")]
[assembly: AssemblyInformationalVersion("1.4.14-8bca")]
[assembly: AssemblyMetadata("Timestamp", "Undefined")]
