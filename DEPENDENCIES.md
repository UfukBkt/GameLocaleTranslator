# Dependency and rights review

Runtime project targets Windows Forms/.NET, no explicit NuGet package references after removal of credential persistence. Upstream Windows Forms MIT: https://github.com/dotnet/winforms/blob/main/LICENSE.TXT. This does not grant rights for all optional runtime/OS distributions. Do not bundle Google/Ollama/model weights.

Test-only resolved dependencies from local assets/lock and package metadata:
- MIT: Microsoft.CodeCoverage 17.14.1, Microsoft.NET.Test.Sdk 17.14.1, Microsoft.TestPlatform.ObjectModel 17.14.1, Microsoft.TestPlatform.TestHost 17.14.1, Newtonsoft.Json 13.0.3. https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/17.14.1
- Apache-2.0: xunit, xunit.assert, xunit.core, xunit.extensibility.core, xunit.extensibility.execution 2.9.3; xunit.analyzers 1.18.0; xunit.runner.visualstudio 3.1.5. https://www.nuget.org/packages/xunit/2.9.3 and https://www.nuget.org/packages/xunit.runner.visualstudio/3.1.5
- xunit.abstractions 2.0.3 uses legacy license URL; upstream Apache-2.0 evidence https://github.com/xunit/abstractions.xunit/blob/main/license.txt . Exact release provenance and notices should be reviewed before redistribution.

No dependency binaries are included in this source export. Lock files fix versions/content hashes; they are not a security/vulnerability clearance. Online vulnerability audit, framework support/lifecycle and applicable notices must be checked before publication. Owner-owned project source is MIT (see LICENSE); third-party components and data retain their own terms. Unverified third-party game PO files and all backups are excluded. Synthetic sample is authored for this test only. Cloud service terms and optional model licenses are separate and not covered by project license.
Multi-format adapter is original user-owned MIT source and uses only .NET standard libraries; no additional dependencies or third-party game data bundled.
