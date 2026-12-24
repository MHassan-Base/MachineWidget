namespace MachineWidget.Core;

/// <summary>One hour of samples, thirty seconds apart. The last one is live.</summary>
public sealed class History
{
    public const int Capacity = 121;
    public static readonly TimeSpan Step = TimeSpan.FromSeconds(30);

    private readonly List<Sample> _samples = new(Capacity + 1);

    public IReadOnlyList<Sample> Samples => _samples;

    public void Add(Sample sample)
    {
        var liveIsRecent = _samples.Count > 1 && sample.At - _samples[^2].At < Step;
        if (liveIsRecent)
        {
            _samples[^1] = sample;
            return;
        }

        _samples.Add(sample);
        if (_samples.Count > Capacity) _samples.RemoveAt(0);
    }
}
