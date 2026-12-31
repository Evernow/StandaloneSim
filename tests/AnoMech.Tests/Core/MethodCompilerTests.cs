using System.Runtime;
using AnoMech.Core;
using AnoMech.Tests.CompiledAhead;

namespace AnoMech.Tests
{
    public class MethodCompilerTests
    {
        private static MethodCompiler Compile(Func<bool> stopped)
        {
            var compiler = new MethodCompiler(stopped);
            compiler.Compile([typeof(Trace), typeof(Pairs)], type => type.Namespace == typeof(Trace).Namespace);
            return compiler;
        }

        // Uncompiled, the first call compiles over a hundred; the few left are .NET's own.
        [Test]
        public void CodeCompiledAheadHasNothingLeftToCompileAndHasNotRun()
        {
            Compile(() => false);
            Assert.That(Trace.Ran, Is.False);
            var before = JitInfo.GetCompiledMethodCount(currentThread: true);
            var total = Trace.FirstRun();
            var left = JitInfo.GetCompiledMethodCount(currentThread: true) - before;
            Assert.Multiple(() =>
            {
                Assert.That(total, Is.EqualTo(9f));
                Assert.That(Trace.Ran, Is.True);
                Assert.That(left, Is.LessThan(25));
            });
        }

        [Test]
        public void ItStopsWhenTold() => Assert.That(Compile(() => true).Compiled, Is.Zero);
    }
}

// Only for the test above: anything else that ran it would have it compiled already.
namespace AnoMech.Tests.CompiledAhead
{
    internal static class Trace
    {
        public static bool Ran;

        public static float FirstRun() => new Pairs().Total();
    }

    internal readonly record struct Spot(int Number, float Angle);

    internal abstract class Mechanic
    {
        public float Total() => Spots().Where(s => s.Number > 1).OrderBy(s => s.Angle).Select(s => s.Angle).ToList().Sum() + Extra();

        protected abstract IEnumerable<Spot> Spots();

        protected virtual float Extra() => 0f;
    }

    internal sealed class Pairs : Mechanic
    {
        private static readonly List<Spot> All = Marked([new(1, 1f), new(2, 2f), new(3, 3f)]);

        protected override IEnumerable<Spot> Spots()
        {
            foreach (var spot in All) yield return spot;
        }

        protected override float Extra() => new Queue<Spot>(All).Dequeue().Number + new Dictionary<int, Spot> { [1] = All[2] }[1].Angle;

        private static List<Spot> Marked(List<Spot> spots)
        {
            Trace.Ran = true;
            return spots;
        }
    }
}
