using System;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Cafe.Web.Security
{
    /// <summary>
    /// Deterministic, tamper-checked URL-safe encryption for numeric IDs and identifiers.
    /// Matches the frontend UrlCryptoService byte-for-byte.
    /// </summary>
    public static class UrlIdProtector
    {
        private const string Prefix = "e_";
        private static readonly byte[] KeyBytes = Encoding.UTF8.GetBytes("LittleTalkCafe_UrlSec_2026_K9x!");

        public static string Protect(string plaintext)
        {
            if (string.IsNullOrEmpty(plaintext)) return string.Empty;
            var plainBytes = Encoding.UTF8.GetBytes(plaintext);
            var tag = ComputeTag(plaintext);
            var output = new byte[4 + plainBytes.Length];
            output[0] = (byte)((tag >> 24) & 0xFF);
            output[1] = (byte)((tag >> 16) & 0xFF);
            output[2] = (byte)((tag >> 8) & 0xFF);
            output[3] = (byte)(tag & 0xFF);

            for (int i = 0; i < plainBytes.Length; i++)
            {
                output[4 + i] = (byte)(plainBytes[i] ^ KeyStreamByte(tag, i));
            }

            var b64 = Convert.ToBase64String(output)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
            return Prefix + b64;
        }

        public static string ProtectInt(int id) => Protect(id.ToString());

        public static bool TryUnprotect(string? token, out string plaintext)
        {
            plaintext = string.Empty;
            if (string.IsNullOrWhiteSpace(token) || !token.StartsWith(Prefix, StringComparison.Ordinal))
            {
                return false;
            }

            try
            {
                var b64 = token.Substring(Prefix.Length)
                    .Replace('-', '+')
                    .Replace('_', '/');
                var mod = b64.Length % 4;
                if (mod == 2) b64 += "==";
                else if (mod == 3) b64 += "=";
                else if (mod == 1) return false;

                var raw = Convert.FromBase64String(b64);
                if (raw.Length < 5) return false;

                uint tag = ((uint)raw[0] << 24) | ((uint)raw[1] << 16) | ((uint)raw[2] << 8) | raw[3];
                var plainBytes = new byte[raw.Length - 4];
                for (int i = 0; i < plainBytes.Length; i++)
                {
                    plainBytes[i] = (byte)(raw[4 + i] ^ KeyStreamByte(tag, i));
                }

                var candidate = Encoding.UTF8.GetString(plainBytes);
                if (ComputeTag(candidate) != tag)
                {
                    return false;
                }

                plaintext = candidate;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsEncryptedToken(string? value) =>
            !string.IsNullOrWhiteSpace(value) && value.StartsWith(Prefix, StringComparison.Ordinal);

        public static string UnprotectIfEncrypted(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return value ?? string.Empty;
            if (IsEncryptedToken(value))
            {
                return TryUnprotect(value, out var plain) ? plain : string.Empty;
            }
            return value;
        }

        private static uint ComputeTag(string value)
        {
            var input = Encoding.UTF8.GetBytes("LittleTalkCafe_UrlSec_2026_K9x!|" + value);
            uint hash = 2166136261u;
            for (int i = 0; i < input.Length; i++)
            {
                hash ^= input[i];
                hash = unchecked(hash * 16777619u);
            }
            return hash;
        }

        private static byte KeyStreamByte(uint tag, int index)
        {
            uint state = tag ^ (uint)(index * 0x9E3779B9u);
            state ^= KeyBytes[index % KeyBytes.Length];
            state = unchecked(state * 2654435761u);
            return (byte)((state >> 16) & 0xFF);
        }
    }

    /// <summary>
    /// Model binder that transparently decrypts e_-prefixed encrypted URL tokens into int/int? route and query parameters.
    /// </summary>
    public class EncryptedIntModelBinder : IModelBinder
    {
        public Task BindModelAsync(ModelBindingContext bindingContext)
        {
            if (bindingContext == null) throw new ArgumentNullException(nameof(bindingContext));

            var valueProviderResult = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
            if (valueProviderResult == ValueProviderResult.None)
            {
                return Task.CompletedTask;
            }

            bindingContext.ModelState.SetModelValue(bindingContext.ModelName, valueProviderResult);
            var raw = valueProviderResult.FirstValue;

            if (string.IsNullOrWhiteSpace(raw))
            {
                if (Nullable.GetUnderlyingType(bindingContext.ModelType) != null)
                {
                    bindingContext.Result = ModelBindingResult.Success(null);
                }
                return Task.CompletedTask;
            }

            if (UrlIdProtector.IsEncryptedToken(raw))
            {
                if (UrlIdProtector.TryUnprotect(raw, out var plain) && int.TryParse(plain, out var decryptedId))
                {
                    bindingContext.Result = ModelBindingResult.Success(decryptedId);
                    return Task.CompletedTask;
                }

                bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, "Invalid or tampered encrypted identifier.");
                return Task.CompletedTask;
            }

            if (int.TryParse(raw, out var parsed))
            {
                bindingContext.Result = ModelBindingResult.Success(parsed);
                return Task.CompletedTask;
            }

            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, $"The value '{raw}' is not valid.");
            return Task.CompletedTask;
        }
    }

    public class EncryptedIntModelBinderProvider : IModelBinderProvider
    {
        public IModelBinder? GetBinder(ModelBinderProviderContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            var modelType = context.Metadata.ModelType;
            if ((modelType == typeof(int) || modelType == typeof(int?)) &&
                (context.BindingInfo.BindingSource == BindingSource.Path ||
                 context.BindingInfo.BindingSource == BindingSource.Query ||
                 context.BindingInfo.BindingSource == null))
            {
                return new EncryptedIntModelBinder();
            }

            return null;
        }
    }
}
