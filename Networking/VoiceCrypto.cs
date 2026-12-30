using System;
using System.Security.Cryptography;
using System.Text;

namespace MultiplayerPlusVoiceChat.Networking
{
    /// <summary>
    /// Optional client-side End-to-End Encryption (E2EE) for voice packets:
    /// AES-256-CBC + HMAC-SHA256 (Encrypt-then-MAC) with PBKDF2-SHA256 derived keys.
    /// The sender's hashed userId, sequence number, and sample rate are authenticated as AAD
    /// so neither the relay server nor a malicious peer can tamper with, downgrade, or spoof packets.
    /// Passphrases and derived keys live strictly in memory (never written to disk or logs).
    /// </summary>
    internal sealed class VoiceCrypto : IDisposable
    {
        public const int IvSize = 16;
        public const int MacSize = 32;
        public const int SenderIdHashSize = 16;
        public const int MaxEnvelopeBytes = IvSize + 512 + MacSize; // 560 bytes

        private const int Pbkdf2Iterations = 100_000;
        private static readonly byte[] DomainSalt =
            Encoding.UTF8.GetBytes("MultiplayerPlusVoiceChat-E2EE-v2-DomainSalt");

        private readonly object _lock = new();
        private byte[]? _encKey;
        private byte[]? _macKey;
        private bool _hasPassphrase;
        private string _activePassphrase = string.Empty;

        public bool IsEnabled
        {
            get
            {
                lock (_lock) return _hasPassphrase && _encKey != null && _macKey != null;
            }
        }

        public string GetPassphraseForUi()
        {
            lock (_lock) return _activePassphrase;
        }

        public void SetPassphrase(string? passphrase)
        {
            string normalized = (passphrase ?? string.Empty).Trim();

            lock (_lock)
            {
                if (string.Equals(normalized, _activePassphrase, StringComparison.Ordinal))
                    return;

                ClearKeysLocked();
                _activePassphrase = normalized;

                if (normalized.Length == 0)
                    return;

                using var kdf = new Rfc2898DeriveBytes(
                    normalized,
                    DomainSalt,
                    Pbkdf2Iterations,
                    HashAlgorithmName.SHA256);
                _encKey = kdf.GetBytes(32);
                _macKey = kdf.GetBytes(32);
                _hasPassphrase = true;
            }
        }

        public static byte[] ComputeSenderIdHash(string? userId)
        {
            using var sha = SHA256.Create();
            byte[] full = sha.ComputeHash(Encoding.UTF8.GetBytes(userId ?? string.Empty));
            byte[] truncated = new byte[SenderIdHashSize];
            Buffer.BlockCopy(full, 0, truncated, 0, SenderIdHashSize);
            return truncated;
        }

        public bool TryEncrypt(
            byte[] plain,
            int plainOffset,
            int plainLength,
            string senderUserId,
            uint sequence,
            ushort sampleRate,
            byte[] envelopeOut,
            out int envelopeLength)
        {
            envelopeLength = 0;
            if (plain == null || plainLength <= 0 || plainOffset < 0 || plainOffset + plainLength > plain.Length)
                return false;

            byte[] encKey;
            byte[] macKey;
            lock (_lock)
            {
                if (!_hasPassphrase || _encKey == null || _macKey == null)
                    return false;
                encKey = (byte[])_encKey.Clone();
                macKey = (byte[])_macKey.Clone();
            }

            try
            {
                byte[] iv = new byte[IvSize];
                using (var rng = RandomNumberGenerator.Create())
                {
                    rng.GetBytes(iv);
                }

                byte[] ciphertext;
                using (var aes = Aes.Create())
                {
                    aes.KeySize = 256;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = encKey;
                    aes.IV = iv;

                    using var encryptor = aes.CreateEncryptor();
                    ciphertext = encryptor.TransformFinalBlock(plain, plainOffset, plainLength);
                }

                int totalLen = IvSize + ciphertext.Length + MacSize;
                if (totalLen > envelopeOut.Length || totalLen > MaxEnvelopeBytes)
                    return false;

                Buffer.BlockCopy(iv, 0, envelopeOut, 0, IvSize);
                Buffer.BlockCopy(ciphertext, 0, envelopeOut, IvSize, ciphertext.Length);

                byte[] senderHash = ComputeSenderIdHash(senderUserId);
                byte[] mac = ComputeMac(macKey, senderHash, sequence, sampleRate, iv, ciphertext, 0, ciphertext.Length);
                Buffer.BlockCopy(mac, 0, envelopeOut, IvSize + ciphertext.Length, MacSize);

                envelopeLength = totalLen;
                return true;
            }
            catch
            {
                envelopeLength = 0;
                return false;
            }
            finally
            {
                Array.Clear(encKey, 0, encKey.Length);
                Array.Clear(macKey, 0, macKey.Length);
            }
        }

        public bool TryDecrypt(
            byte[] envelope,
            int envelopeOffset,
            int envelopeLength,
            string senderUserId,
            uint sequence,
            ushort sampleRate,
            byte[] plainOut,
            out int plainLength)
        {
            plainLength = 0;
            // Minimum envelope: IV (16) + 1 AES block (16) + HMAC (32) = 64 bytes
            if (envelope == null ||
                envelopeOffset < 0 ||
                envelopeLength < IvSize + 16 + MacSize ||
                envelopeLength > MaxEnvelopeBytes ||
                envelopeOffset + envelopeLength > envelope.Length)
            {
                return false;
            }

            int cipherLen = envelopeLength - IvSize - MacSize;
            if (cipherLen <= 0 || (cipherLen % 16) != 0)
                return false;

            byte[] encKey;
            byte[] macKey;
            lock (_lock)
            {
                if (!_hasPassphrase || _encKey == null || _macKey == null)
                    return false;
                encKey = (byte[])_encKey.Clone();
                macKey = (byte[])_macKey.Clone();
            }

            try
            {
                byte[] iv = new byte[IvSize];
                Buffer.BlockCopy(envelope, envelopeOffset, iv, 0, IvSize);
                int cipherOffset = envelopeOffset + IvSize;
                int macOffset = cipherOffset + cipherLen;

                byte[] senderHash = ComputeSenderIdHash(senderUserId);
                byte[] expectedMac = ComputeMac(macKey, senderHash, sequence, sampleRate, iv, envelope, cipherOffset, cipherLen);

                if (!FixedTimeEquals(expectedMac, 0, envelope, macOffset, MacSize))
                    return false;

                byte[] plaintext;
                using (var aes = Aes.Create())
                {
                    aes.KeySize = 256;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = encKey;
                    aes.IV = iv;

                    using var decryptor = aes.CreateDecryptor();
                    plaintext = decryptor.TransformFinalBlock(envelope, cipherOffset, cipherLen);
                }

                if (plaintext.Length > plainOut.Length)
                {
                    Array.Clear(plaintext, 0, plaintext.Length);
                    return false;
                }

                Buffer.BlockCopy(plaintext, 0, plainOut, 0, plaintext.Length);
                plainLength = plaintext.Length;
                Array.Clear(plaintext, 0, plaintext.Length);
                return true;
            }
            catch
            {
                plainLength = 0;
                return false;
            }
            finally
            {
                Array.Clear(encKey, 0, encKey.Length);
                Array.Clear(macKey, 0, macKey.Length);
            }
        }

        private static byte[] ComputeMac(
            byte[] macKey,
            byte[] senderHash,
            uint sequence,
            ushort sampleRate,
            byte[] iv,
            byte[] cipher,
            int cipherOffset,
            int cipherLen)
        {
            using var hmac = new HMACSHA256(macKey);
            byte[] aad = new byte[SenderIdHashSize + 4 + 2 + IvSize + 2];
            int pos = 0;
            Buffer.BlockCopy(senderHash, 0, aad, pos, SenderIdHashSize);
            pos += SenderIdHashSize;

            aad[pos++] = (byte)(sequence & 0xFF);
            aad[pos++] = (byte)((sequence >> 8) & 0xFF);
            aad[pos++] = (byte)((sequence >> 16) & 0xFF);
            aad[pos++] = (byte)((sequence >> 24) & 0xFF);

            aad[pos++] = (byte)(sampleRate & 0xFF);
            aad[pos++] = (byte)((sampleRate >> 8) & 0xFF);

            Buffer.BlockCopy(iv, 0, aad, pos, IvSize);
            pos += IvSize;

            aad[pos++] = (byte)(cipherLen & 0xFF);
            aad[pos++] = (byte)((cipherLen >> 8) & 0xFF);

            hmac.TransformBlock(aad, 0, aad.Length, aad, 0);
            hmac.TransformFinalBlock(cipher, cipherOffset, cipherLen);
            return hmac.Hash;
        }

        private static bool FixedTimeEquals(byte[] a, int aOffset, byte[] b, int bOffset, int count)
        {
            int diff = 0;
            for (int i = 0; i < count; i++)
                diff |= a[aOffset + i] ^ b[bOffset + i];
            return diff == 0;
        }

        private void ClearKeysLocked()
        {
            if (_encKey != null)
            {
                Array.Clear(_encKey, 0, _encKey.Length);
                _encKey = null;
            }
            if (_macKey != null)
            {
                Array.Clear(_macKey, 0, _macKey.Length);
                _macKey = null;
            }
            _hasPassphrase = false;
            _activePassphrase = string.Empty;
        }

        public void Dispose()
        {
            lock (_lock)
            {
                ClearKeysLocked();
            }
        }
    }
}
