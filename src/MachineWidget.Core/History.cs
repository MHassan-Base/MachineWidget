namespace MachineWidget.Core;

/// <summary>One hour of samples, thirty seconds apart. The last one is live.</summary>
public sealed class History
{
    public const int Capacity = 121;
    public static readonly TimeSpan Step = TimeSpan.FromSeconds(30);

    private readonly List<Sample> _samples = new(Capacity + 1);

    public IList<Sample> Samples => _samples.AsReadOnly();

    public void Add(Sample sample)
    {
        var liveHasSettled = _samples.Count < 2 || _samples[^1].At - _samples[^2].At >= Step;
        if (!liveHasSettled) _samples.RemoveAt(_samples.Count - 1);

        _samples.Add(sample);
        if (_samples.Count > Capacity) _samples.RemoveAt(0);
    }
}
