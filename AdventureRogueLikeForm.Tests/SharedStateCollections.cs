using Xunit;

namespace AdventureRogueLikeForm.Tests;

/// <summary>
/// Tests that swap the shared enemy spell library (EnemySpellLibrary is static) run in this
/// collection, alone and after the others, so a test loading the real file can't swap the
/// library out from under them halfway through.
/// </summary>
[CollectionDefinition("Enemy spell library", DisableParallelization = true)]
public class EnemySpellLibraryCollection { }
