using static SuperTransp.Core.Interfaces;

namespace SuperTransp.Core
{
	// Stores the pictures in a folder of the server: FtpSettings:BaseUrl, always a full path
	// (e.g. "D:/imagenes-supervision/"). The paths received start with that folder.
	public class LocalFileStorageService : IFileStorageService
	{
		private readonly string _root;

		public LocalFileStorageService(IConfiguration configuration)
		{
			_root = GetRootFolder(configuration);
		}

		public static string GetRootFolder(IConfiguration configuration)
		{
			var baseFolder = configuration["FtpSettings:BaseUrl"];

			if (string.IsNullOrWhiteSpace(baseFolder) || !Path.IsPathFullyQualified(baseFolder))
				throw new InvalidOperationException("FtpSettings:BaseUrl debe ser la ruta completa de la carpeta de fotos en este servidor (ej. D:/imagenes-supervision/). Ya no se admite una dirección ftp://. Revisa appsettings.json.");

			return Path.TrimEndingDirectorySeparator(Path.GetFullPath(baseFolder));
		}

		public Task DeleteFilesInFolderAsync(string folderPath)
		{
			var folder = Resolve(folderPath);
			if (!Directory.Exists(folder)) return Task.CompletedTask;

			foreach (var file in Directory.GetFiles(folder))
				File.Delete(file);

			Directory.Delete(folder);
			return Task.CompletedTask;
		}

		public async Task UploadFileAsync(Stream fileStream, string folderPath, string fileName)
		{
			Directory.CreateDirectory(Resolve(folderPath));

			await using var target = new FileStream(Resolve($"{folderPath}/{fileName}"), FileMode.Create, FileAccess.Write, FileShare.None);
			await fileStream.CopyToAsync(target);
		}

		// Empty if the folder does not exist: nobody has uploaded pictures yet
		public Task<List<string>> ListFilesAsync(string folderPath)
		{
			var folder = Resolve(folderPath);
			var files = Directory.Exists(folder)
				? Directory.GetFiles(folder).Select(file => Path.GetFileName(file)).Order(StringComparer.OrdinalIgnoreCase).ToList()
				: new List<string>();

			return Task.FromResult(files);
		}

		public Task<bool> FolderExistsAsync(string folderPath) => Task.FromResult(Directory.Exists(Resolve(folderPath)));

		public Task CreateFolderAsync(string folderPath)
		{
			Directory.CreateDirectory(Resolve(folderPath));
			return Task.CompletedTask;
		}

		public Task DeleteFolderAsync(string folderPath)
		{
			Directory.Delete(Resolve(folderPath));
			return Task.CompletedTask;
		}

		public Task TransferFileAsync(string sourcePath, string destinationPath)
		{
			File.Copy(Resolve(sourcePath), Resolve(destinationPath), overwrite: true);
			return Task.CompletedTask;
		}

		public Task DeleteFileAsync(string filePath)
		{
			var file = Resolve(filePath);

			// File.Delete ignores a missing file but not a missing folder
			if (File.Exists(file)) File.Delete(file);

			return Task.CompletedTask;
		}

		// Every path goes through here: nothing outside the pictures folder, nor the folder itself, can be touched
		private string Resolve(string path)
		{
			var fullPath = Path.GetFullPath(path);

			if (!fullPath.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
				throw new UnauthorizedAccessException("The path is outside the pictures folder");

			return Path.TrimEndingDirectorySeparator(fullPath);
		}
	}
}
