using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace UserIdentityDesktop.Data;

internal interface IRefreshCredentialStore
{
    string? Read(string key);
    bool Write(string key, string token);
    void Delete(string key);
}

internal sealed class RefreshCredentialStore : IRefreshCredentialStore
{
    private const string Service = "Fire User Connect";
    private const string WindowsVault = "advapi32.dll";
    private const string AppleVault = "/System/Library/Frameworks/Security.framework/Security";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string LibSecret = "libsecret-1.so.0";
    private const string Glib = "libglib-2.0.so.0";
    private const string Attribute = "session";
    private const uint GenericCredential = 1;
    private const uint PersistOnThisComputer = 2;
    private const int DuplicateKeychainItem = -25299;

    public string? Read(string key)
    {
        if (OperatingSystem.IsWindows())
        {
            if (!CredRead(Service + "/" + key, GenericCredential, 0, out var credential)) return null;
            try
            {
                var data = Marshal.PtrToStructure<WindowsCredential>(credential);
                return ReadUtf8(data.Blob, data.BlobSize);
            }
            finally { CredFree(credential); }
        }

        if (OperatingSystem.IsMacOS())
        {
            if (FindKeychainItem(IntPtr.Zero, Service.Length, Service, key.Length, key,
                out var length, out var data, out var item) != 0) return null;
            try { return ReadUtf8(data, length); }
            finally
            {
                FreeKeychainContent(IntPtr.Zero, data);
                CFRelease(item);
            }
        }

        if (!OperatingSystem.IsLinux()) return null;
        var schema = CreateSecretSchema("net.fireuser.Connect.RefreshSession", 0, Attribute, 0, IntPtr.Zero);
        try
        {
            var data = LookupSecret(schema, IntPtr.Zero, out var error, Attribute, key, IntPtr.Zero);
            if (error != IntPtr.Zero) FreeError(error);
            if (data == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUTF8(data); }
            finally { FreeSecret(data); }
        }
        finally { UnrefSecretSchema(schema); }
    }

    public bool Write(string key, string token)
    {
        if (OperatingSystem.IsLinux())
        {
            var schema = CreateSecretSchema("net.fireuser.Connect.RefreshSession", 0, Attribute, 0, IntPtr.Zero);
            try
            {
                var stored = StoreSecret(schema, IntPtr.Zero, Service, token, IntPtr.Zero, out var error,
                    Attribute, key, IntPtr.Zero);
                if (error != IntPtr.Zero) FreeError(error);
                return stored != 0;
            }
            finally { UnrefSecretSchema(schema); }
        }

        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS()) return false;
        var bytes = Encoding.UTF8.GetBytes(token);
        if (bytes.Length > 2560)
        {
            CryptographicOperations.ZeroMemory(bytes);
            return false;
        }

        var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            var blob = pinned.AddrOfPinnedObject();
            if (OperatingSystem.IsWindows())
            {
                var credential = new WindowsCredential
                {
                    Type = GenericCredential,
                    Target = Service + "/" + key,
                    Persist = PersistOnThisComputer,
                    Blob = blob,
                    BlobSize = bytes.Length
                };
                return CredWrite(ref credential, 0);
            }

            var status = AddKeychainItem(IntPtr.Zero, Service.Length, Service, key.Length, key,
                bytes.Length, blob, IntPtr.Zero);
            if (status != DuplicateKeychainItem) return status == 0;
            if (FindKeychainItemReference(IntPtr.Zero, Service.Length, Service, key.Length, key,
                IntPtr.Zero, IntPtr.Zero, out var item) != 0) return false;
            try { return UpdateKeychainItem(item, IntPtr.Zero, bytes.Length, blob) == 0; }
            finally { CFRelease(item); }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
            pinned.Free();
        }
    }

    public void Delete(string key)
    {
        if (OperatingSystem.IsWindows())
        {
            CredDelete(Service + "/" + key, GenericCredential, 0);
        }
        else if (OperatingSystem.IsMacOS())
        {
            if (FindKeychainItemReference(IntPtr.Zero, Service.Length, Service, key.Length, key,
                IntPtr.Zero, IntPtr.Zero, out var item) != 0) return;
            try { DeleteKeychainItem(item); }
            finally { CFRelease(item); }
        }
        else if (OperatingSystem.IsLinux())
        {
            var schema = CreateSecretSchema("net.fireuser.Connect.RefreshSession", 0, Attribute, 0, IntPtr.Zero);
            try
            {
                ClearSecret(schema, IntPtr.Zero, out var error, Attribute, key, IntPtr.Zero);
                if (error != IntPtr.Zero) FreeError(error);
            }
            finally { UnrefSecretSchema(schema); }
        }
    }

    private static string? ReadUtf8(IntPtr data, int length) =>
        data != IntPtr.Zero && length is > 0 and <= 2560 ? Marshal.PtrToStringUTF8(data, length) : null;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowsCredential
    {
        public uint Flags;
        public uint Type;
        public string Target;
        public string? Comment;
        public uint LastWrittenLow;
        public uint LastWrittenHigh;
        public int BlobSize;
        public IntPtr Blob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string? Alias;
        public string? UserName;
    }

    [DllImport(WindowsVault, EntryPoint = "CredReadW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);
    [DllImport(WindowsVault, EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool CredWrite(ref WindowsCredential credential, uint flags);
    [DllImport(WindowsVault, EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool CredDelete(string target, uint type, uint flags);
    [DllImport(WindowsVault)]
    private static extern void CredFree(IntPtr credential);

    [DllImport(AppleVault, EntryPoint = "SecKeychainFindGenericPassword")]
    private static extern int FindKeychainItem(IntPtr keychain, int serviceLength, string service,
        int accountLength, string account, out int length, out IntPtr data, out IntPtr item);
    [DllImport(AppleVault, EntryPoint = "SecKeychainFindGenericPassword")]
    private static extern int FindKeychainItemReference(IntPtr keychain, int serviceLength, string service,
        int accountLength, string account, IntPtr length, IntPtr data, out IntPtr item);
    [DllImport(AppleVault, EntryPoint = "SecKeychainAddGenericPassword")]
    private static extern int AddKeychainItem(IntPtr keychain, int serviceLength, string service,
        int accountLength, string account, int length, IntPtr data, IntPtr item);
    [DllImport(AppleVault, EntryPoint = "SecKeychainItemModifyAttributesAndData")]
    private static extern int UpdateKeychainItem(IntPtr item, IntPtr attributes, int length, IntPtr data);
    [DllImport(AppleVault, EntryPoint = "SecKeychainItemFreeContent")]
    private static extern int FreeKeychainContent(IntPtr attributes, IntPtr data);
    [DllImport(AppleVault, EntryPoint = "SecKeychainItemDelete")]
    private static extern int DeleteKeychainItem(IntPtr item);
    [DllImport(CoreFoundation)]
    private static extern void CFRelease(IntPtr value);

    [DllImport(LibSecret, EntryPoint = "secret_schema_new")]
    private static extern IntPtr CreateSecretSchema(string name, int flags, string attribute, int attributeType, IntPtr end);
    [DllImport(LibSecret, EntryPoint = "secret_schema_unref")]
    private static extern void UnrefSecretSchema(IntPtr schema);
    [DllImport(LibSecret, EntryPoint = "secret_password_lookup_sync")]
    private static extern IntPtr LookupSecret(IntPtr schema, IntPtr cancellation, out IntPtr error,
        string attribute, string key, IntPtr end);
    [DllImport(LibSecret, EntryPoint = "secret_password_store_sync")]
    private static extern int StoreSecret(IntPtr schema, IntPtr collection, string label, string token,
        IntPtr cancellation, out IntPtr error, string attribute, string key, IntPtr end);
    [DllImport(LibSecret, EntryPoint = "secret_password_clear_sync")]
    private static extern int ClearSecret(IntPtr schema, IntPtr cancellation, out IntPtr error,
        string attribute, string key, IntPtr end);
    [DllImport(LibSecret, EntryPoint = "secret_password_free")]
    private static extern void FreeSecret(IntPtr secret);
    [DllImport(Glib, EntryPoint = "g_error_free")]
    private static extern void FreeError(IntPtr error);
}
