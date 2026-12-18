# Media adapter

Upstream https://github.com/Widdit/now-playing-service at commit 2336c5fc6c57300bc7cf5fa85c7f273042bb86b1. See LICENSE in this directory.

The local GlassBoard source distribution includes the patched helper in src/NeteaseMusicHelper.cs. The upstream project supplies GetMusicStatus/lib/Interop.UIAutomationClient.dll. GlassBoard includes the same build reference in verification/build-refs. Build.ps1 uses /link to embed the required COM interfaces.

Local changes in the GlassBoard package include C# 5 compatibility, track and window matching, worker recovery, and bounded retention of measured progress. The upstream license and notices are kept.
