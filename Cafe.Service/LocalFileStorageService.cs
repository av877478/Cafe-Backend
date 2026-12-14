using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Cafe.Service
{
    public class LocalFileStorageService : IFileStorageService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<LocalFileStorageService> _logger;
        private const long MaxFileSizeBytes = 50 * 1024 * 1024; // 50 MB limit

        // Supported 3D formats
        private static readonly HashSet<string> AllowedModelExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".glb",
            ".gltf",
            ".usdz",
            ".bin",
            ".obj"
        };

        // Supported Image formats (SVG excluded to prevent stored XSS)
        private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg",
            ".jpeg",
            ".png",
            ".webp",
            ".avif",
            ".gif",
            ".bmp",
            ".ico",
            ".tiff",
            ".tif",
            ".heic",
            ".heif",
            ".jfif",
            ".pjpeg",
            ".pjp"
        };

        public LocalFileStorageService(IConfiguration configuration, ILogger<LocalFileStorageService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<string> SaveModelFileAsync(Stream fileStream, string originalFileName, string? contentType, long fileSize)
        {
            var extension = Path.GetExtension(originalFileName)?.ToLowerInvariant();

            // If an image format was supplied to model endpoint, route to image saving seamlessly
            if (!string.IsNullOrWhiteSpace(extension) && AllowedImageExtensions.Contains(extension))
            {
                return await SaveImageFileAsync(fileStream, originalFileName, contentType, fileSize);
            }

            return await SaveFileInternalAsync(fileStream, originalFileName, fileSize, AllowedModelExtensions, "models");
        }

        public async Task<string> SaveImageFileAsync(Stream fileStream, string originalFileName, string? contentType, long fileSize)
        {
            return await SaveFileInternalAsync(fileStream, originalFileName, fileSize, AllowedImageExtensions, "images");
        }

        private async Task<string> SaveFileInternalAsync(
            Stream fileStream,
            string originalFileName,
            long fileSize,
            HashSet<string> allowedExtensions,
            string subFolder)
        {
            if (fileStream == null || fileStream.Length == 0)
            {
                throw new ArgumentException("The uploaded file is empty.", nameof(fileStream));
            }

            if (fileSize > MaxFileSizeBytes)
            {
                throw new InvalidOperationException($"File size ({fileSize / (1024 * 1024)} MB) exceeds the maximum allowed limit of 50 MB.");
            }

            var extension = Path.GetExtension(originalFileName)?.ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(extension) || !allowedExtensions.Contains(extension))
            {
                throw new InvalidOperationException($"Unsupported file format '{extension}'. Allowed formats: {string.Join(", ", allowedExtensions)}");
            }

            await ValidateMagicBytesAsync(fileStream, extension);

            var baseDir = AppContext.BaseDirectory;
            var uploadsFolder = Path.Combine(baseDir, "wwwroot", "uploads", subFolder);

            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }

            var sanitizedBaseName = Path.GetFileNameWithoutExtension(originalFileName).Replace(" ", "_");
            if (sanitizedBaseName.Length > 30) sanitizedBaseName = sanitizedBaseName.Substring(0, 30);

            var uniqueFileName = $"{sanitizedBaseName}_{Guid.NewGuid():N}{extension}";
            var destinationFilePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var outputStream = new FileStream(destinationFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await fileStream.CopyToAsync(outputStream);
            }

            _logger.LogInformation("File saved to disk ({Folder}): {Path}", subFolder, destinationFilePath);

            // Return relative URL for static file serving
            return $"/uploads/{subFolder}/{uniqueFileName}";
        }

        private static async Task ValidateMagicBytesAsync(Stream fileStream, string extension)
        {
            if (!fileStream.CanSeek) return;

            long originalPos = fileStream.Position;
            byte[] header = new byte[12];
            int bytesRead = await fileStream.ReadAsync(header, 0, header.Length);
            fileStream.Position = originalPos;

            if (bytesRead < 4)
            {
                throw new InvalidOperationException("File is too small or corrupted.");
            }

            bool valid = extension switch
            {
                ".jpg" or ".jpeg" or ".jfif" or ".pjpeg" or ".pjp" => header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
                ".png" => header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47,
                ".gif" => header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38,
                ".bmp" => header[0] == 0x42 && header[1] == 0x4D,
                ".webp" => bytesRead >= 12 && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                           header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
                ".glb" => header[0] == 0x67 && header[1] == 0x6C && header[2] == 0x54 && header[3] == 0x46, // "glTF"
                ".usdz" => header[0] == 0x50 && header[1] == 0x4B, // ZIP "PK"
                _ => true
            };

            if (!valid)
            {
                throw new InvalidOperationException($"File content does not match the declared '{extension}' format.");
            }
        }

        public Task<bool> DeleteFileAsync(string fileUrl)
        {
            if (string.IsNullOrWhiteSpace(fileUrl)) return Task.FromResult(false);

            try
            {
                var uploadsRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "wwwroot", "uploads"));
                var cleanPath = fileUrl.TrimStart('/');
                var candidatePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "wwwroot", cleanPath.Replace('/', Path.DirectorySeparatorChar)));

                // Prevent path traversal outside wwwroot/uploads
                if (!candidatePath.StartsWith(uploadsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning("Blocked path traversal attempt in DeleteFileAsync: {Url}", fileUrl);
                    return Task.FromResult(false);
                }

                if (File.Exists(candidatePath))
                {
                    File.Delete(candidatePath);
                    _logger.LogInformation("Deleted file: {Path}", candidatePath);
                    return Task.FromResult(true);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to delete file from URL: {Url}", fileUrl);
            }

            return Task.FromResult(false);
        }
    }
}
