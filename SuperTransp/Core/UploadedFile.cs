using System.Text.RegularExpressions;

namespace SuperTransp.Core
{
	// Checks for the files uploaded by the users. Neither the name nor the content type sent by the browser is trusted:
	// the extension of the saved file always comes from its first bytes.
	public static class UploadedFile
	{
		private const int HeaderLength = 12;

		// One folder name of a storage path: no separators, no leading dot, no "..", nothing with a meaning in a URL
		private static readonly Regex FolderNameRegex = new(@"^(?!.*\.\.)[\p{L}\p{N}][\p{L}\p{N} ._-]*\z", RegexOptions.CultureInvariant);

		// Returns the extension (with dot) of an allowed file, or null if the content is anything else
		public static async Task<string?> GetSafeExtensionAsync(Stream stream, bool allowPdf)
		{
			var header = new byte[HeaderLength];
			int length = await stream.ReadAtLeastAsync(header, HeaderLength, throwOnEndOfStream: false);
			stream.Position = 0;

			if (length < HeaderLength) return null;

			if (StartsWith(header, 0, 0xFF, 0xD8, 0xFF)) return ".jpg";
			if (StartsWith(header, 0, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)) return ".png";
			if (StartsWith(header, 0, "GIF87a"u8) || StartsWith(header, 0, "GIF89a"u8)) return ".gif";
			if (StartsWith(header, 0, "RIFF"u8) && StartsWith(header, 8, "WEBP"u8)) return ".webp";
			if (allowPdf && StartsWith(header, 0, "%PDF-"u8)) return ".pdf";

			return null;
		}

		public static bool IsSafeFolderName(string? name)
		{
			return !string.IsNullOrWhiteSpace(name) && FolderNameRegex.IsMatch(name.Trim());
		}

		private static bool StartsWith(byte[] header, int offset, params byte[] signature) => StartsWith(header, offset, signature.AsSpan());

		private static bool StartsWith(byte[] header, int offset, ReadOnlySpan<byte> signature) => header.AsSpan(offset).StartsWith(signature);
	}
}
