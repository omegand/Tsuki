using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Tsuki.Core.Settings;

internal sealed partial class WindowsStartupRegistrationService : IStartupRegistrationService
{
    private const string RunSubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Tsuki";
    private const uint KeyQueryValue = 0x0001;
    private const uint KeySetValue = 0x0002;
    private const uint RegSz = 1;
    private const uint RegExpandSz = 2;
    private const int ErrorSuccess = 0;
    private const int ErrorFileNotFound = 2;
    private const int ErrorAccessDenied = 5;
    private const int ErrorMoreData = 234;
    private static readonly IntPtr HkeyCurrentUser = new(unchecked((int)0x80000001));

    public bool IsSupported => OperatingSystem.IsWindows();

    public bool IsEnabled()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        var openResult = RegOpenKeyExW(
            HkeyCurrentUser,
            RunSubKeyPath,
            0,
            KeyQueryValue,
            out var keyHandle);

        if (openResult == ErrorFileNotFound)
            return false;

        if (openResult != ErrorSuccess)
            ThrowForError(openResult);

        try
        {
            var command = ReadStartupCommand(keyHandle);
            return IsCommandForExecutable(command, Environment.ProcessPath);
        }
        finally
        {
            _ = RegCloseKey(keyHandle);
        }
    }

    public void SetEnabled(bool enabled)
    {
        if (!OperatingSystem.IsWindows())
            return;

        if (enabled)
        {
            WriteStartupCommand();
            return;
        }

        DeleteStartupCommand();
    }

    private static string? ReadStartupCommand(IntPtr keyHandle)
    {
        uint dataSize = 0;
        var sizeResult = RegQueryValueExW(
            keyHandle,
            ValueName,
            IntPtr.Zero,
            out var valueType,
            lpData: null,
            ref dataSize);

        if (sizeResult == ErrorFileNotFound)
            return null;

        if (sizeResult != ErrorSuccess && sizeResult != ErrorMoreData)
            ThrowForError(sizeResult);

        if (dataSize == 0 || (valueType != RegSz && valueType != RegExpandSz))
            return null;

        var buffer = new byte[dataSize];
        var readResult = RegQueryValueExW(
            keyHandle,
            ValueName,
            IntPtr.Zero,
            out valueType,
            buffer,
            ref dataSize);

        if (readResult == ErrorFileNotFound)
            return null;

        if (readResult != ErrorSuccess)
            ThrowForError(readResult);

        if (dataSize == 0 || (valueType != RegSz && valueType != RegExpandSz))
            return null;

        var byteCount = Math.Min((int)dataSize, buffer.Length);
        return Encoding.Unicode.GetString(buffer, 0, byteCount).TrimEnd('\0');
    }

    private static void WriteStartupCommand()
    {
        var executablePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            throw new InvalidOperationException(
                "Unable to determine the current executable path.");
        }

        var command = FormatLaunchCommand(executablePath);
        var createResult = RegCreateKeyExW(
            HkeyCurrentUser,
            RunSubKeyPath,
            0,
            lpClass: null,
            0,
            KeySetValue,
            IntPtr.Zero,
            out var keyHandle,
            out _);

        if (createResult != ErrorSuccess)
            ThrowForError(createResult);

        try
        {
            var payload = Encoding.Unicode.GetBytes(command + '\0');
            var setResult = RegSetValueExW(
                keyHandle,
                ValueName,
                0,
                RegSz,
                payload,
                (uint)payload.Length);

            if (setResult != ErrorSuccess)
                ThrowForError(setResult);
        }
        finally
        {
            _ = RegCloseKey(keyHandle);
        }
    }

    private static void DeleteStartupCommand()
    {
        var openResult = RegOpenKeyExW(
            HkeyCurrentUser,
            RunSubKeyPath,
            0,
            KeySetValue,
            out var deleteKeyHandle);

        if (openResult == ErrorFileNotFound)
            return;

        if (openResult != ErrorSuccess)
            ThrowForError(openResult);

        try
        {
            var deleteResult = RegDeleteValueW(deleteKeyHandle, ValueName);
            if (deleteResult != ErrorSuccess && deleteResult != ErrorFileNotFound)
                ThrowForError(deleteResult);
        }
        finally
        {
            _ = RegCloseKey(deleteKeyHandle);
        }
    }

    internal static string FormatLaunchCommand(string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        return $"\"{executablePath.Trim().Trim('"')}\"";
    }

    internal static bool IsCommandForExecutable(string? command, string? executablePath)
    {
        if (string.IsNullOrWhiteSpace(command) || string.IsNullOrWhiteSpace(executablePath))
            return false;

        var trimmedCommand = command.Trim();
        var trimmedExecutable = executablePath.Trim().Trim('"');
        if (trimmedExecutable.Length == 0)
            return false;

        if (trimmedCommand[0] == '"')
        {
            var closingQuoteOffset = trimmedCommand.AsSpan(1).IndexOf('"');
            if (closingQuoteOffset <= 0)
                return false;

            var closingQuote = closingQuoteOffset + 1;

            if (closingQuote < trimmedCommand.Length - 1 &&
                !char.IsWhiteSpace(trimmedCommand[closingQuote + 1]))
            {
                return false;
            }

            var quotedPath = trimmedCommand[1..closingQuote];
            return string.Equals(quotedPath, trimmedExecutable, StringComparison.OrdinalIgnoreCase);
        }

        if (string.Equals(trimmedCommand, trimmedExecutable, StringComparison.OrdinalIgnoreCase))
            return true;

        return trimmedCommand.StartsWith(trimmedExecutable, StringComparison.OrdinalIgnoreCase) &&
               trimmedCommand.Length > trimmedExecutable.Length &&
               char.IsWhiteSpace(trimmedCommand[trimmedExecutable.Length]);
    }

    private static void ThrowForError(int errorCode)
    {
        if (errorCode == ErrorAccessDenied)
            throw new UnauthorizedAccessException(new Win32Exception(errorCode).Message);

        throw new Win32Exception(errorCode);
    }

    [LibraryImport("advapi32.dll", EntryPoint = "RegOpenKeyExW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegOpenKeyExW(
        IntPtr hKey,
        string lpSubKey,
        uint ulOptions,
        uint samDesired,
        out IntPtr phkResult);

    [LibraryImport("advapi32.dll", EntryPoint = "RegCreateKeyExW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegCreateKeyExW(
        IntPtr hKey,
        string lpSubKey,
        uint reserved,
        string? lpClass,
        uint dwOptions,
        uint samDesired,
        IntPtr lpSecurityAttributes,
        out IntPtr phkResult,
        out uint lpdwDisposition);

    [LibraryImport("advapi32.dll", EntryPoint = "RegQueryValueExW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegQueryValueExW(
        IntPtr hKey,
        string lpValueName,
        IntPtr lpReserved,
        out uint lpType,
        [Out] byte[]? lpData,
        ref uint lpcbData);

    [LibraryImport("advapi32.dll", EntryPoint = "RegSetValueExW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegSetValueExW(
        IntPtr hKey,
        string lpValueName,
        uint reserved,
        uint dwType,
        ReadOnlySpan<byte> lpData,
        uint cbData);

    [LibraryImport("advapi32.dll", EntryPoint = "RegDeleteValueW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegDeleteValueW(IntPtr hKey, string lpValueName);

    [LibraryImport("advapi32.dll", EntryPoint = "RegCloseKey")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RegCloseKey(IntPtr hKey);
}
