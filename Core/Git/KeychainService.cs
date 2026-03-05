using System.Runtime.InteropServices;
using Grafx.Core.Models;

namespace Grafx.Core.Git;

public static class KeychainService
{
    private const string ServiceName = "Grafx.GitClient";

    public static Result<string> GetToken(string account)
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                return GetMacOSToken(account);
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return GetWindowsToken(account);
            return GetLinuxToken(account);
        }
        catch (Exception ex)
        {
            return Result<string>.Fail(ex.Message);
        }
    }

    public static Result SaveToken(string account, string token)
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                return SaveMacOSToken(account, token);
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return SaveWindowsToken(account, token);
            return SaveLinuxToken(account, token);
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    private static Result<string> GetMacOSToken(string account)
    {
        try
        {
            var result = RunProcess("security",
                $"find-generic-password -a {account} -s {ServiceName} -w");
            if (result is null) return Result<string>.Fail("Token not found in keychain.");
            return Result<string>.Ok(result.Trim());
        }
        catch
        {
            return Result<string>.Fail("Token not found in keychain.");
        }
    }

    private static Result SaveMacOSToken(string account, string token)
    {
        try
        {
            RunProcess("security",
                $"delete-generic-password -a {account} -s {ServiceName}");
        }
        catch { }

        try
        {
            RunProcess("security",
                $"add-generic-password -a {account} -s {ServiceName} -w {token}");
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ex.Message);
        }
    }

    private static Result<string> GetWindowsToken(string account)
    {
        var data = CredentialManager.Read($"{ServiceName}:{account}");
        if (data is null) return Result<string>.Fail("Token not found.");
        return Result<string>.Ok(data);
    }

    private static Result SaveWindowsToken(string account, string token)
    {
        CredentialManager.Write($"{ServiceName}:{account}", token);
        return Result.Ok();
    }

    private static Result<string> GetLinuxToken(string account)
    {
        var path = GetLinuxStorePath(account);
        if (!File.Exists(path)) return Result<string>.Fail("Token not found.");
        return Result<string>.Ok(File.ReadAllText(path).Trim());
    }

    private static Result SaveLinuxToken(string account, string token)
    {
        var path = GetLinuxStorePath(account);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, token);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return Result.Ok();
    }

    private static string GetLinuxStorePath(string account) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".config", "grafx", $"{account}.pat");

    private static string? RunProcess(string fileName, string args)
    {
        using var process = new System.Diagnostics.Process();
        process.StartInfo = new System.Diagnostics.ProcessStartInfo
        {
            FileName = fileName,
            Arguments = args,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        process.Start();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0) return null;
        return output;
    }
}

internal static class CredentialManager
{
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CredWrite([In] ref CREDENTIAL credential, uint flags);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr credential);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDENTIAL
    {
        public uint Flags;
        public uint Type;
        public string TargetName;
        public string Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string TargetAlias;
        public string UserName;
    }

    public static string? Read(string target)
    {
        if (!CredRead(target, 1, 0, out var ptr)) return null;
        try
        {
            var cred = Marshal.PtrToStructure<CREDENTIAL>(ptr);
            return Marshal.PtrToStringUni(cred.CredentialBlob, (int)(cred.CredentialBlobSize / 2));
        }
        finally
        {
            CredFree(ptr);
        }
    }

    public static void Write(string target, string secret)
    {
        var blob = System.Text.Encoding.Unicode.GetBytes(secret);
        var handle = GCHandle.Alloc(blob, GCHandleType.Pinned);
        try
        {
            var cred = new CREDENTIAL
            {
                Type = 1,
                TargetName = target,
                CredentialBlobSize = (uint)blob.Length,
                CredentialBlob = handle.AddrOfPinnedObject(),
                Persist = 2,
                UserName = target
            };
            CredWrite(ref cred, 0);
        }
        finally
        {
            handle.Free();
        }
    }
}
