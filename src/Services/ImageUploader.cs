using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace XRPC.Services
{
    public static class ImageUploader
    {
        private const long MaxBytes = 15 * 1024 * 1024; // 15 MB

        public static bool IsValidImageUrl(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            string trimmed = value.Trim();

            // Reject dangerous URI schemes and whitespace
            if (trimmed.IndexOf(' ') >= 0) return false;
            if (trimmed.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)) return false;
            if (trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return false;
            if (trimmed.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return false;

            if (trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            {
                Uri parsed;
                return Uri.TryCreate(trimmed, UriKind.Absolute, out parsed);
            }

            // Allow plain Discord Asset Keys (letters, digits, underscore, dash)
            if (trimmed.Contains(":")) return false;
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                bool ok = char.IsLetterOrDigit(c) || c == '_' || c == '-';
                if (!ok) return false;
            }
            return trimmed.Length > 0 && trimmed.Length <= 128;
        }

        public static async Task<string> UploadToCatboxAsync(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                throw new FileNotFoundException("Seçilen resim dosyası bulunamadı.", filePath);
            }

            FileInfo fi = new FileInfo(filePath);
            if (fi.Length <= 0)
            {
                throw new InvalidOperationException("Seçilen dosya boş.");
            }
            if (fi.Length > MaxBytes)
            {
                throw new InvalidOperationException("Resim boyutu 15 MB sınırını aşıyor.");
            }

            string ext = (fi.Extension ?? "").ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".gif" && ext != ".webp")
            {
                throw new InvalidOperationException("Desteklenen formatlar: PNG, JPG, GIF, WEBP.");
            }

            using (HttpClient client = new HttpClient())
            {
                client.Timeout = TimeSpan.FromSeconds(45);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("XRPC/1.0 (+https://github.com/xv71cv/XRPC)");

                using (MultipartFormDataContent form = new MultipartFormDataContent())
                {
                    form.Add(new StringContent("fileupload"), "reqtype");
                    byte[] bytes = File.ReadAllBytes(filePath);
                    ByteArrayContent fileContent = new ByteArrayContent(bytes);
                    form.Add(fileContent, "fileToUpload", fi.Name);

                    HttpResponseMessage resp = await client.PostAsync("https://catbox.moe/user/api.php", form);
                    string body = (await resp.Content.ReadAsStringAsync()).Trim();
                    if (!resp.IsSuccessStatusCode || !body.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException("Yükleme başarısız oldu: " + body);
                    }
                    return body;
                }
            }
        }
    }
}
