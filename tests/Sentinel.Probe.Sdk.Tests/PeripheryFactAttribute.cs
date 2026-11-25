using System;
using Xunit;

namespace Sentinel.Probe.Sdk.Tests;

// A [Fact] for the same-machine periphery round trip (#478). When SENTINEL_PERIPHERY_BIN is
// unset the test reports as Skipped rather than passing silently, so `dotnet test` prints
// `Skipped: 2` instead of a clean summary. `just test` also sets
// SENTINEL_REQUIRE_PERIPHERY_BIN=1: then Skip stays null, the test runs, and the missing binary
// fails it, so a skipped round trip fails the gate.
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class PeripheryFactAttribute : FactAttribute
{
    public PeripheryFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SENTINEL_PERIPHERY_BIN"))
            && Environment.GetEnvironmentVariable("SENTINEL_REQUIRE_PERIPHERY_BIN") != "1")
        {
            Skip = "SENTINEL_PERIPHERY_BIN is unset; harness-probe-sdk-dotnet builds sentinel-periphery and sets it";
        }
    }
}
