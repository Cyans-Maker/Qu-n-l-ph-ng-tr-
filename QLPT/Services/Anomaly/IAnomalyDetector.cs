namespace QLPT.Services.Anomaly;

public interface IAnomalyDetector
{
	bool IsAnomalous(IReadOnlyList<int> lastReadingsIncludingCurrent);
}










