using System;
namespace UHPA.Playground
{
    public sealed class LabRecorder
    {
        private readonly LabSample[] samples;
        public int Count
        {
            get; private set;
        }
        public int Dropped
        {
            get; private set;
        }
        public LabRecorder(int capacity)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));
            samples = new LabSample[capacity];
        }
        public void Record(in LabSample sample)
        {
            if (Count < samples.Length)
                samples[Count++] = sample;
            else
                Dropped++;
        }
        public LabSample[] ToArray()
        {
            var copy = new LabSample[Count];
            Array.Copy(samples, copy, Count);
            return copy;
        }
    }
}
