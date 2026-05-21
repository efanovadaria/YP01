using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace YP01.Helpers
{
    public static class CoverHelper
    {
        public static string CoversDirectory =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "YP01",
                "Covers");

        /// <summary>Находит файл обложки по полному, относительному или сохранённому пути.</summary>
        public static string ResolveCoverPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            path = path.Trim().Trim('"');

            if (path.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            {
                try { path = new Uri(path).LocalPath; }
                catch { /* оставляем как есть */ }
            }

            if (Path.IsPathRooted(path) && File.Exists(path))
                return Path.GetFullPath(path);

            var bases = new[]
            {
                AppDomain.CurrentDomain.BaseDirectory,
                Directory.GetCurrentDirectory()
            };

            foreach (var baseDir in bases)
            {
                if (string.IsNullOrEmpty(baseDir))
                    continue;
                try
                {
                    var combined = Path.GetFullPath(Path.Combine(baseDir, path));
                    if (File.Exists(combined))
                        return combined;
                }
                catch { }
            }

            var inCovers = Path.Combine(CoversDirectory, path);
            if (File.Exists(inCovers))
                return inCovers;

            var byFileName = Path.Combine(CoversDirectory, Path.GetFileName(path));
            if (File.Exists(byFileName))
                return byFileName;

            return null;
        }

        public static string PickCoverFile(Window owner)
        {
            var dlg = new OpenFileDialog
            {
                Filter = "Изображения|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp|Все файлы|*.*",
                Title = "Выберите файл обложки"
            };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }

        /// <summary>Копирует обложку в локальное хранилище приложения (путь всегда будет рабочим).</summary>
        public static string ImportToAppStorage(string sourcePath, int bookId)
        {
            if (bookId <= 0)
                return null;

            var resolved = ResolveCoverPath(sourcePath) ?? sourcePath;
            if (!File.Exists(resolved))
                return null;

            var ext = Path.GetExtension(resolved);
            if (string.IsNullOrEmpty(ext) || ext.Length > 5)
                ext = ".jpg";

            Directory.CreateDirectory(CoversDirectory);
            var dest = Path.Combine(CoversDirectory, bookId + ext.ToLowerInvariant());
            File.Copy(resolved, dest, overwrite: true);
            return dest;
        }

        public static BitmapImage LoadBitmap(string path, int decodePixelWidth = 0)
        {
            var resolved = ResolveCoverPath(path);
            if (resolved == null)
                return null;

            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                if (decodePixelWidth > 0)
                    image.DecodePixelWidth = decodePixelWidth;
                image.UriSource = new Uri(resolved, UriKind.Absolute);
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch
            {
                return null;
            }
        }
    }
}
