namespace QLPT.Services.OCR;

public interface IOcrService
{
	Task<int?> ExtractReadingAsync(string imagePath, CancellationToken ct = default);
}










