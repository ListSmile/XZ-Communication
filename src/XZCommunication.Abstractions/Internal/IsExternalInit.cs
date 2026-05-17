// Polyfill so init-only setters and records work on netstandard2.0.
// Safe to include in addition to any framework that already defines this type.
namespace System.Runtime.CompilerServices;

internal static class IsExternalInit { }
