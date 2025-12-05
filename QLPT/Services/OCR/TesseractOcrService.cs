using Tesseract;
using System.Text.RegularExpressions;

namespace QLPT.Services.OCR;

public class TesseractOcrService : IOcrService
{
	public Task<int?> ExtractReadingAsync(string imagePath, CancellationToken ct = default)
	{
		// Note: Requires tessdata in executing directory or TESSDATA_PREFIX environment variable
		return Task.Run(() =>
		{
			using var engine = new TesseractEngine("./tessdata", "eng", EngineMode.Default);
			using var img = Pix.LoadFromFile(imagePath);
			using var page = engine.Process(img);
			var text = page.GetText();
			var match = Regex.Match(text, "(\\d{1,7})");
			if (match.Success && int.TryParse(match.Groups[1].Value, out var value))
			{
				return value;
			}
			return (int?)null;
		}, ct);
	}
}










