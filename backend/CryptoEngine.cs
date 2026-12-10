using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace GhostPapers
{
    public class SssShare
    {
        public byte X { get; set; }
        public byte[] Y { get; set; }
    }

    public class OfflinePayloadData
    {
        public bool ValidFormat { get; set; }
        public bool ValidSignature { get; set; }
        public bool ValidCredentials { get; set; }
        public bool WithinWindow { get; set; }
        public int CenterNumber { get; set; }
        public uint RepoHash32 { get; set; }
        public long WindowStartUnix { get; set; }
        public long WindowEndUnix { get; set; }
        public byte[] KeyHash16 { get; set; }
        public byte[] PaperDigest16 { get; set; }
        public int RawBytes { get; set; }
        public int EncodedBytes { get; set; }
        public string Error { get; set; }
    }

    public static class CryptoEngine
    {
        // Master server keys (in production loaded from HSM/KMS; deterministic fallback per process/seed)
        private static readonly byte[] OrganiserSigningKey = Sha256Bytes("GHOST-PAPERS-ORGANISER-ED-HMAC-ROOT-2026");
        private static readonly byte[] OfflineAuthRootKey = Sha256Bytes("GHOST-PAPERS-OFFLINE-CAPSULE-ROOT-2026");
        private static readonly byte[] SessionSigningKey = Sha256Bytes("GHOST-PAPERS-SESSION-JWT-HMAC-2026");
        private static readonly RNGCryptoServiceProvider Rng = new RNGCryptoServiceProvider();

        public static byte[] RandomBytes(int len)
        {
            var buf = new byte[len];
            Rng.GetBytes(buf);
            return buf;
        }

        public static string Sha256Hex(string input)
        {
            return ToHex(Sha256Bytes(input));
        }

        public static byte[] Sha256Bytes(string input)
        {
            return Sha256Bytes(Encoding.UTF8.GetBytes(input ?? ""));
        }

        public static byte[] Sha256Bytes(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                return sha.ComputeHash(data ?? new byte[0]);
            }
        }

        public static string HmacSha256Hex(string message)
        {
            return ToHex(HmacSha256Bytes(OrganiserSigningKey, Encoding.UTF8.GetBytes(message ?? "")));
        }

        public static string HmacSha256Hex(byte[] key, string message)
        {
            return ToHex(HmacSha256Bytes(key, Encoding.UTF8.GetBytes(message ?? "")));
        }

        public static byte[] HmacSha256Bytes(byte[] key, byte[] data)
        {
            using (var hmac = new HMACSHA256(key))
            {
                return hmac.ComputeHash(data ?? new byte[0]);
            }
        }

        public static bool ConstantTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= (a[i] ^ b[i]);
            return diff == 0;
        }

        public static bool ConstantTimeEqualsHex(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= (a[i] ^ b[i]);
            return diff == 0;
        }

        public static string ToHex(byte[] bytes)
        {
            if (bytes == null) return "";
            var sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
            {
                sb.Append(bytes[i].ToString("x2"));
            }
            return sb.ToString();
        }

        public static string Base64UrlEncode(byte[] data)
        {
            return Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public static byte[] Base64UrlDecode(string s)
        {
            string b64 = (s ?? "").Replace('-', '+').Replace('_', '/');
            int mod = b64.Length % 4;
            if (mod == 2) b64 += "==";
            else if (mod == 3) b64 += "=";
            else if (mod == 1) throw new FormatException("Invalid Base64Url length");
            return Convert.FromBase64String(b64);
        }

        // Session token signing/verifying
        public static string SignSessionToken(string payloadJson)
        {
            string b64 = Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
            string sig = Base64UrlEncode(HmacSha256Bytes(SessionSigningKey, Encoding.UTF8.GetBytes(b64)));
            return b64 + "." + sig;
        }

        public static string VerifySessionToken(string token)
        {
            if (string.IsNullOrEmpty(token)) return null;
            int dot = token.IndexOf('.');
            if (dot <= 0 || dot >= token.Length - 1) return null;
            string b64 = token.Substring(0, dot);
            string sig = token.Substring(dot + 1);
            string expectedSig = Base64UrlEncode(HmacSha256Bytes(SessionSigningKey, Encoding.UTF8.GetBytes(b64)));
            if (!ConstantTimeEqualsHex(sig, expectedSig)) return null;
            try
            {
                return Encoding.UTF8.GetString(Base64UrlDecode(b64));
            }
            catch
            {
                return null;
            }
        }

        // Authenticated Encryption: GZip + AES-256-CBC + HMAC-SHA256 (Encrypt-then-MAC)
        public static void EncryptPaper(byte[] dek32, string plaintextJson, out string ivB64, out string cipherB64, out string hmacB64)
        {
            byte[] encKey = HmacSha256Bytes(dek32, Encoding.UTF8.GetBytes("aes-enc-key"));
            byte[] macKey = HmacSha256Bytes(dek32, Encoding.UTF8.GetBytes("hmac-auth-key"));
            byte[] rawBytes = Encoding.UTF8.GetBytes(plaintextJson);
            byte[] plainBytes;
            using (var gzMs = new MemoryStream())
            {
                using (var gz = new GZipStream(gzMs, CompressionMode.Compress, true))
                {
                    gz.Write(rawBytes, 0, rawBytes.Length);
                }
                plainBytes = gzMs.ToArray();
            }
            byte[] iv = RandomBytes(16);
            byte[] cipherBytes;

            using (var aes = new AesCryptoServiceProvider())
            {
                aes.KeySize = 256;
                aes.BlockSize = 128;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = encKey;
                aes.IV = iv;
                using (var ms = new MemoryStream())
                using (var cs = new CryptoStream(ms, aes.CreateEncryptor(), CryptoStreamMode.Write))
                {
                    cs.Write(plainBytes, 0, plainBytes.Length);
                    cs.FlushFinalBlock();
                    cipherBytes = ms.ToArray();
                }
            }

            byte[] macInput = new byte[iv.Length + cipherBytes.Length];
            Buffer.BlockCopy(iv, 0, macInput, 0, iv.Length);
            Buffer.BlockCopy(cipherBytes, 0, macInput, iv.Length, cipherBytes.Length);
            byte[] tag = HmacSha256Bytes(macKey, macInput);

            ivB64 = Convert.ToBase64String(iv);
            cipherB64 = Convert.ToBase64String(cipherBytes);
            hmacB64 = Convert.ToBase64String(tag);
        }

        public static string DecryptPaper(byte[] dek32, string ivB64, string cipherB64, string hmacB64)
        {
            byte[] encKey = HmacSha256Bytes(dek32, Encoding.UTF8.GetBytes("aes-enc-key"));
            byte[] macKey = HmacSha256Bytes(dek32, Encoding.UTF8.GetBytes("hmac-auth-key"));
            byte[] iv = Convert.FromBase64String(ivB64);
            byte[] cipherBytes = Convert.FromBase64String(cipherB64);
            byte[] providedTag = Convert.FromBase64String(hmacB64);

            byte[] macInput = new byte[iv.Length + cipherBytes.Length];
            Buffer.BlockCopy(iv, 0, macInput, 0, iv.Length);
            Buffer.BlockCopy(cipherBytes, 0, macInput, iv.Length, cipherBytes.Length);
            byte[] expectedTag = HmacSha256Bytes(macKey, macInput);
            if (!ConstantTimeEquals(providedTag, expectedTag))
            {
                throw new CryptographicException("Authenticated decryption failed: HMAC mismatch.");
            }

            using (var aes = new AesCryptoServiceProvider())
            {
                aes.KeySize = 256;
                aes.BlockSize = 128;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = encKey;
                aes.IV = iv;
                using (var ms = new MemoryStream())
                {
                    using (var cs = new CryptoStream(ms, aes.CreateDecryptor(), CryptoStreamMode.Write))
                    {
                        cs.Write(cipherBytes, 0, cipherBytes.Length);
                        cs.FlushFinalBlock();
                    }
                    byte[] compressed = ms.ToArray();
                    using (var inMs = new MemoryStream(compressed))
                    using (var gz = new GZipStream(inMs, CompressionMode.Decompress))
                    using (var outMs = new MemoryStream())
                    {
                        gz.CopyTo(outMs);
                        return Encoding.UTF8.GetString(outMs.ToArray());
                    }
                }
            }
        }

        // GF(256) Arithmetic with Rijndael irreducible polynomial 0x11B
        private static byte GfMul(byte a, byte b)
        {
            byte p = 0;
            byte aa = a;
            byte bb = b;
            for (int i = 0; i < 8; i++)
            {
                if ((bb & 1) != 0) p ^= aa;
                bool hiBit = (aa & 0x80) != 0;
                aa <<= 1;
                if (hiBit) aa ^= 0x1B;
                bb >>= 1;
            }
            return p;
        }

        private static byte GfPow(byte a, int exp)
        {
            byte res = 1;
            byte baseVal = a;
            int e = exp;
            while (e > 0)
            {
                if ((e & 1) != 0) res = GfMul(res, baseVal);
                baseVal = GfMul(baseVal, baseVal);
                e >>= 1;
            }
            return res;
        }

        private static byte GfInv(byte a)
        {
            if (a == 0) throw new DivideByZeroException("Zero has no multiplicative inverse in GF(256)");
            return GfPow(a, 254);
        }

        // Shamir's Secret Sharing: split 32-byte secret into n shares with threshold k
        public static List<SssShare> SplitSecret(byte[] secret, int threshold, int totalShares, string deterministicSeed)
        {
            if (secret == null || secret.Length != 32) throw new ArgumentException("Secret must be 32 bytes.");
            if (threshold < 2 || threshold > totalShares) throw new ArgumentException("Invalid SSS parameters.");

            // Derive deterministic or random polynomial coefficients per byte
            // Using HMAC-based expansion of deterministicSeed + random entropy fallback
            byte[][] coeffs = new byte[threshold - 1][];
            for (int c = 0; c < threshold - 1; c++)
            {
                if (!string.IsNullOrEmpty(deterministicSeed))
                {
                    coeffs[c] = HmacSha256Bytes(OrganiserSigningKey, Encoding.UTF8.GetBytes(deterministicSeed + ":sss-coeff:" + c));
                }
                else
                {
                    coeffs[c] = RandomBytes(32);
                }
            }

            var shares = new List<SssShare>(totalShares);
            for (int x = 1; x <= totalShares; x++)
            {
                byte bx = (byte)x;
                byte[] y = new byte[32];
                for (int i = 0; i < 32; i++)
                {
                    byte val = secret[i];
                    byte xPow = bx;
                    for (int c = 0; c < threshold - 1; c++)
                    {
                        val ^= GfMul(coeffs[c][i], xPow);
                        xPow = GfMul(xPow, bx);
                    }
                    y[i] = val;
                }
                shares.Add(new SssShare { X = bx, Y = y });
            }
            return shares;
        }

        public static byte[] ReconstructSecret(List<SssShare> shares)
        {
            if (shares == null || shares.Count < 3) throw new ArgumentException("At least 3 shares are required.");
            // Deduplicate by X
            var unique = new List<SssShare>();
            var seenX = new HashSet<byte>();
            for (int i = 0; i < shares.Count; i++)
            {
                if (shares[i] != null && shares[i].Y != null && shares[i].Y.Length == 32 && !seenX.Contains(shares[i].X))
                {
                    seenX.Add(shares[i].X);
                    unique.Add(shares[i]);
                }
            }
            if (unique.Count < 3) throw new ArgumentException("At least 3 distinct shares are required.");

            // Use first 3 distinct shares (degree-2 polynomial)
            int k = 3;
            byte[] secret = new byte[32];
            for (int m = 0; m < k; m++)
            {
                byte xm = unique[m].X;
                byte basis = 1;
                for (int j = 0; j < k; j++)
                {
                    if (j == m) continue;
                    byte xj = unique[j].X;
                    byte num = xj; // 0 ^ xj
                    byte den = (byte)(xm ^ xj);
                    basis = GfMul(basis, GfMul(num, GfInv(den)));
                }
                for (int i = 0; i < 32; i++)
                {
                    secret[i] ^= GfMul(unique[m].Y[i], basis);
                }
            }
            return secret;
        }

        public static string FormatShareToken(string centerId, SssShare share)
        {
            // 1 byte x + 32 bytes y + 3 bytes checksum = 36 bytes
            byte[] raw = new byte[36];
            raw[0] = share.X;
            Buffer.BlockCopy(share.Y, 0, raw, 1, 32);
            byte[] chk = HmacSha256Bytes(OrganiserSigningKey, Encoding.UTF8.GetBytes(centerId + ":" + share.X + ":" + ToHex(share.Y)));
            raw[33] = chk[0];
            raw[34] = chk[1];
            raw[35] = chk[2];
            return "GP3-" + centerId + "-T" + share.X + "-" + Base64UrlEncode(raw);
        }

        public static SssShare ParseShareToken(string centerId, string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return null;
            string trimmed = token.Trim();
            string prefix = "GP3-" + centerId + "-T";
            if (!trimmed.StartsWith(prefix)) return null;
            int sep = trimmed.IndexOf('-', prefix.Length);
            if (sep <= prefix.Length || sep >= trimmed.Length - 1) return null;
            string payloadB64 = trimmed.Substring(sep + 1);
            try
            {
                byte[] raw = Base64UrlDecode(payloadB64);
                if (raw.Length != 36) return null;
                byte x = raw[0];
                byte[] y = new byte[32];
                Buffer.BlockCopy(raw, 1, y, 0, 32);
                byte[] chk = HmacSha256Bytes(OrganiserSigningKey, Encoding.UTF8.GetBytes(centerId + ":" + x + ":" + ToHex(y)));
                if (raw[33] != chk[0] || raw[34] != chk[1] || raw[35] != chk[2]) return null;
                return new SssShare { X = x, Y = y };
            }
            catch
            {
                return null;
            }
        }

        // Compact Offline Release Payload strictly <= 200 bytes (97 bytes raw -> 135 bytes encoded string)
        public static void BuildOfflinePayload(
            string repoId,
            int centerNumber,
            string centerId,
            string centerPasscode,
            long windowStartUnix,
            long windowEndUnix,
            byte[] dek32,
            string paperDigestHex,
            out string encodedPayload,
            out int rawBytes,
            out int encodedBytes)
        {
            byte[] raw = new byte[97];
            raw[0] = (byte)'G';
            raw[1] = (byte)'P';
            raw[2] = 0x01; // Version 1

            // Center number (2 bytes big-endian)
            raw[3] = (byte)((centerNumber >> 8) & 0xFF);
            raw[4] = (byte)(centerNumber & 0xFF);

            // Repo hash 32-bit (4 bytes)
            byte[] repoHash = Sha256Bytes(repoId);
            Buffer.BlockCopy(repoHash, 0, raw, 5, 4);

            // Release window start/end uint32 (8 bytes)
            uint ws = (uint)Math.Max(0, windowStartUnix);
            uint we = (uint)Math.Max(0, windowEndUnix);
            WriteUInt32BE(raw, 9, ws);
            WriteUInt32BE(raw, 13, we);

            // Key commitment 16 bytes
            byte[] keyHash = Sha256Bytes(dek32);
            Buffer.BlockCopy(keyHash, 0, raw, 17, 16);

            // Paper digest 16 bytes
            byte[] paperBytes = HexToBytes(paperDigestHex);
            Buffer.BlockCopy(paperBytes, 0, raw, 33, Math.Min(16, paperBytes.Length));

            // Center credential commitment 16 bytes
            byte[] credCheck = HmacSha256Bytes(OfflineAuthRootKey, Encoding.UTF8.GetBytes(centerId + ":" + centerPasscode));
            Buffer.BlockCopy(credCheck, 0, raw, 49, 16);

            // Organiser HMAC over bytes 0..64 (32 bytes)
            byte[] body = new byte[65];
            Buffer.BlockCopy(raw, 0, body, 0, 65);
            byte[] mac = HmacSha256Bytes(OfflineAuthRootKey, body);
            Buffer.BlockCopy(mac, 0, raw, 65, 32);

            encodedPayload = "GPO1:" + Base64UrlEncode(raw);
            rawBytes = raw.Length; // 97
            encodedBytes = Encoding.ASCII.GetByteCount(encodedPayload); // 135
        }

        public static OfflinePayloadData VerifyAndDecodeOfflinePayload(
            string encodedPayload,
            string repoId,
            string expectedCenterId,
            int expectedCenterNumber,
            string providedPasscode,
            long nowUnix)
        {
            var res = new OfflinePayloadData();
            if (string.IsNullOrWhiteSpace(encodedPayload))
            {
                res.Error = "Empty offline payload.";
                return res;
            }
            string trimmed = encodedPayload.Trim();
            res.EncodedBytes = Encoding.ASCII.GetByteCount(trimmed);
            if (res.EncodedBytes > 200)
            {
                res.Error = "Payload exceeds strict 200-byte offline limit (" + res.EncodedBytes + " bytes).";
                return res;
            }
            if (!trimmed.StartsWith("GPO1:"))
            {
                res.Error = "Invalid offline payload prefix (expected GPO1:).";
                return res;
            }

            byte[] raw;
            try
            {
                raw = Base64UrlDecode(trimmed.Substring(5));
            }
            catch
            {
                res.Error = "Malformed Base64Url encoding.";
                return res;
            }

            res.RawBytes = raw.Length;
            if (raw.Length != 97 || raw[0] != (byte)'G' || raw[1] != (byte)'P' || raw[2] != 0x01)
            {
                res.Error = "Invalid binary capsule header or length (expected 97 bytes).";
                return res;
            }
            res.ValidFormat = true;

            byte[] body = new byte[65];
            Buffer.BlockCopy(raw, 0, body, 0, 65);
            byte[] providedMac = new byte[32];
            Buffer.BlockCopy(raw, 65, providedMac, 0, 32);
            byte[] expectedMac = HmacSha256Bytes(OfflineAuthRootKey, body);
            res.ValidSignature = ConstantTimeEquals(providedMac, expectedMac);

            res.CenterNumber = (raw[3] << 8) | raw[4];
            res.RepoHash32 = ReadUInt32BE(raw, 5);
            res.WindowStartUnix = ReadUInt32BE(raw, 9);
            res.WindowEndUnix = ReadUInt32BE(raw, 13);

            res.KeyHash16 = new byte[16];
            Buffer.BlockCopy(raw, 17, res.KeyHash16, 0, 16);
            res.PaperDigest16 = new byte[16];
            Buffer.BlockCopy(raw, 33, res.PaperDigest16, 0, 16);

            byte[] expectedRepoHash = Sha256Bytes(repoId);
            uint expectedRepo32 = ReadUInt32BE(expectedRepoHash, 0);
            if (res.CenterNumber != expectedCenterNumber)
            {
                res.Error = "Offline payload bound to Center #" + res.CenterNumber + ", not " + expectedCenterId + ".";
                return res;
            }
            if (res.RepoHash32 != expectedRepo32)
            {
                res.Error = "Offline payload does not match repository " + repoId + ".";
                return res;
            }

            byte[] credProvided = new byte[16];
            Buffer.BlockCopy(raw, 49, credProvided, 0, 16);
            byte[] credExpected = new byte[16];
            byte[] credFull = HmacSha256Bytes(OfflineAuthRootKey, Encoding.UTF8.GetBytes(expectedCenterId + ":" + (providedPasscode ?? "")));
            Buffer.BlockCopy(credFull, 0, credExpected, 0, 16);
            res.ValidCredentials = ConstantTimeEquals(credProvided, credExpected);

            res.WithinWindow = (nowUnix >= res.WindowStartUnix && nowUnix <= res.WindowEndUnix);

            if (!res.ValidSignature) res.Error = "Offline capsule HMAC signature verification failed.";
            else if (!res.ValidCredentials) res.Error = "Invalid center passcode for offline capsule.";
            else if (!res.WithinWindow) res.Error = "Current time is outside the offline capsule release window.";

            return res;
        }

        private static void WriteUInt32BE(byte[] buf, int offset, uint val)
        {
            buf[offset] = (byte)((val >> 24) & 0xFF);
            buf[offset + 1] = (byte)((val >> 16) & 0xFF);
            buf[offset + 2] = (byte)((val >> 8) & 0xFF);
            buf[offset + 3] = (byte)(val & 0xFF);
        }

        private static uint ReadUInt32BE(byte[] buf, int offset)
        {
            return ((uint)buf[offset] << 24) | ((uint)buf[offset + 1] << 16) | ((uint)buf[offset + 2] << 8) | (uint)buf[offset + 3];
        }

        public static byte[] HexToBytes(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return new byte[0];
            int len = hex.Length / 2;
            byte[] res = new byte[len];
            for (int i = 0; i < len; i++)
            {
                res[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            }
            return res;
        }
    }
}
