# Applies HP2-Redrive-EU.hp2patch to the original European image of Need for Speed: Hot Pursuit 2
# (US image: -Patch HP2-Redrive-US.hp2patch).
# Usage: powershell -ExecutionPolicy Bypass -File apply-patch.ps1 -Source "<original.iso>" -Target "HP2-Redrive-EU.iso" [-Patch HP2-Redrive-EU.hp2patch]
# The original is only read. Its length and SHA1 are checked first, the SHA1 of the result afterwards.
# Patch format: "HP2PATCH1", length + SHA1 of the original, length + SHA1 of the result, then gzip: blocks of (int64 position, int32 length, data), end = -1.
param([Parameter(Mandatory = $true)][string]$Source, [Parameter(Mandatory = $true)][string]$Target, [string]$Patch = '')
if (-not $Patch) { $Patch = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'HP2-Redrive-EU.hp2patch' }
Add-Type -TypeDefinition @'
using System; using System.IO; using System.IO.Compression; using System.Security.Cryptography; using System.Text;
public static class Hp2PatchApply
{
    static byte[] Sha(string f) { using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20)) using (var h = SHA1.Create()) return h.ComputeHash(s); }
    public static string Apply(string src, string patch, string dst)
    {
        using (var p = new FileStream(patch, FileMode.Open, FileAccess.Read))
        {
            var r = new BinaryReader(p); if (Encoding.ASCII.GetString(r.ReadBytes(9)) != "HP2PATCH1") return "ERROR: not an HP2 patch file.";
            long ls = r.ReadInt64(); byte[] hs = r.ReadBytes(20); long ld = r.ReadInt64(); byte[] hd = r.ReadBytes(20);
            if (new FileInfo(src).Length != ls || BitConverter.ToString(Sha(src)) != BitConverter.ToString(hs)) return "ERROR: this is not the expected original image (length or SHA1 differ).";
            File.Copy(src, dst, true); File.SetAttributes(dst, FileAttributes.Normal);
            using (var o = new FileStream(dst, FileMode.Open, FileAccess.ReadWrite)) using (var z = new GZipStream(p, CompressionMode.Decompress)) using (var zr = new BinaryReader(z))
            {
                o.SetLength(ld); while (true) { long pos = zr.ReadInt64(); if (pos < 0) break; int n = zr.ReadInt32(); var d = zr.ReadBytes(n); o.Position = pos; o.Write(d, 0, n); }
            }
            return BitConverter.ToString(Sha(dst)) == BitConverter.ToString(hd) ? "Done. Result verified: " + dst : "ERROR: the result does not match the expected checksum.";
        }
    }
}
'@
$full = { param($x) if ([IO.Path]::IsPathRooted($x)) { $x } else { Join-Path (Get-Location) $x } }
$s = & $full $Source; $t = & $full $Target; $pf = & $full $Patch
if (-not (Test-Path $s)) { "ERROR: original not found: $s"; exit 1 }
if ((Test-Path $t) -and ((Resolve-Path $t).Path -eq (Resolve-Path $s).Path)) { 'ERROR: target and original are the same file.'; exit 1 }
'Checking and patching, this takes a few minutes ...'
[Hp2PatchApply]::Apply($s, $pf, $t)
