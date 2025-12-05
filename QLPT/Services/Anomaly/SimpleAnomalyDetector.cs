namespace QLPT.Services.Anomaly;

public class SimpleAnomalyDetector : IAnomalyDetector
{
	// Flag as anomaly if current delta is > 3x median of previous deltas
	public bool IsAnomalous(IReadOnlyList<int> readings)
	{
		if (readings.Count < 3) return false;
		var deltas = new List<int>();
		for (int i = 1; i < readings.Count; i++)
		{
			var delta = readings[i] - readings[i - 1];
			if (delta >= 0) deltas.Add(delta);
		}
		if (deltas.Count < 2) return false;
		deltas.Sort();
		var median = deltas[deltas.Count / 2];
		var currentDelta = readings[^1] - readings[^2];
		return median > 0 && currentDelta > 3 * median;
	}
}










