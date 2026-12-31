using System;
using System.Collections.Generic;

namespace ProceduralGen.Wfc.Core
{
    public sealed class WfcSetup
    {
        public PatternSet Patterns { get; }
        public AdjacencyRules Rules { get; }
        public GenerationOptions Options { get; }
        public IReadOnlyList<IWfcConstraint> Constraints { get; }

        public WfcSetup(PatternSet patterns, AdjacencyRules rules, GenerationOptions options,
                        IReadOnlyList<IWfcConstraint> constraints = null)
        {
            Patterns = patterns ?? throw new ArgumentNullException(nameof(patterns));
            Rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Options = options ?? throw new ArgumentNullException(nameof(options));
            Constraints = constraints ?? Array.Empty<IWfcConstraint>();
        }

        public WfcGeneration CreateGeneration() => CreateGeneration(Options.Seed);

        public WfcGeneration CreateGeneration(int seed, IReadOnlyList<IWfcConstraint> extraConstraints = null)
        {
            var constraints = new List<IWfcConstraint>(Constraints);
            if (extraConstraints != null) constraints.AddRange(extraConstraints);
            return new WfcGeneration(Patterns, Rules, Options.WithSeed(seed), constraints);
        }
    }
}
