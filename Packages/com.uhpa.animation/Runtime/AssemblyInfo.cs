using System.Runtime.CompilerServices;

// Frozen validation code uses internal SupportMath.
[assembly: InternalsVisibleTo("UHPA.Validation")]
// Package tests inspect registry internals (LiveCount).
[assembly: InternalsVisibleTo("UHPA.Tests.EditMode")]
// The editor hook disposes shared native data before a domain reload.
[assembly: InternalsVisibleTo("UHPA.Editor")]
