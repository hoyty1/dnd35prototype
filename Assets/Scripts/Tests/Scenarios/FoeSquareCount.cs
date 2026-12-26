#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Tests.Scenarios
{
    /// <summary>
    /// How often a side of a soak fight knows no foe's square (batch 17 step 12, docs/designs/fair_sight_batch17.md). At every
    /// turn start and turn end each of the two sides is asked once: does any of its creatures that is alive and awake remember
    /// a square (LastKnownPositionTracker, right or wrong; whoever sees a foe remembers its square, SightRecorder) of any
    /// living foe, and is one of those squares right? A side with nobody awake, or without a living foe, is not asked. Reads
    /// only: it rolls nothing, writes to no creature and emits no trace event, so no hash moves. Each run with soak jobs
    /// writes foe-squares.tsv (one line per round), which <see cref="Aggregate"/> merges for the soak report's "foeSquares".
    /// <para>When the samples are taken: at the turn start before the acting creature looks around and rolls its Listen and
    /// Spot checks (GameManager publishes TurnStartedEvent before PerceptionRules.ProcessTurnStart), at the turn end after
    /// everybody's last look and the call-outs (GameManager.RunEndOfTurnEffects). So a foe found at the turn start still
    /// counts as unknown at that sample.</para>
    /// <para>Round 0, the surprise round, is counted apart because one side is surprised. It measures sight, not awareness:
    /// a surprised creature too gets the squares of the foes in its view from the first look (SightRecorder.StartOfBattle).
    /// Awareness is the soak's "surprise" block.</para>
    /// </summary>
    internal sealed class FoeSquareCount
    {
        public const string RowsFile = "foe-squares.tsv";

        /// <summary>One round of one job: how often each side was asked, how often it remembered no square, and how often no right one (the former included).</summary>
        public sealed class RoundRow
        {
            public string Id;
            public int Seed, Rep, Round, PartyAsked, PartyNone, PartyNoneRight, EnemyAsked, EnemyNone, EnemyNoneRight;
        }

        private enum Knows { NotAsked, NoSquare, WrongSquaresOnly, ARightSquare }

        public readonly List<RoundRow> Rows = new List<RoundRow>();

        /// <summary>
        /// Takes one sample. Null, or what went wrong: the count is a statistic, so the caller notes the fault and drops the
        /// job's count instead of letting it read as a fault of the game.
        /// </summary>
        public string TrySample(GameManager gm)
        {
            try
            {
                Sample(gm.CurrentRound, gm.GetCombatantsForRules());
                return null;
            }
            catch (Exception ex)
            {
                return ex.GetType().Name + ": " + ex.Message;
            }
        }

        private void Sample(int round, IReadOnlyList<CharacterController> actors)
        {
            RoundRow row = Rows.Count > 0 && Rows[Rows.Count - 1].Round == round ? Rows[Rows.Count - 1] : null;
            if (row == null)
                Rows.Add(row = new RoundRow { Round = round });
            Knows party = Ask(CharacterTeam.Player, actors), enemy = Ask(CharacterTeam.Enemy, actors);
            if (party != Knows.NotAsked)
            {
                row.PartyAsked++;
                if (party == Knows.NoSquare)
                    row.PartyNone++;
                if (party != Knows.ARightSquare)
                    row.PartyNoneRight++;
            }
            if (enemy != Knows.NotAsked)
            {
                row.EnemyAsked++;
                if (enemy == Knows.NoSquare)
                    row.EnemyNone++;
                if (enemy != Knows.ARightSquare)
                    row.EnemyNoneRight++;
            }
        }

        private static bool InPlay(CharacterController c)
            => c != null && c.Stats != null && !c.IsDead && !c.IsRemovedFromPlay && c.gameObject.activeInHierarchy;

        /// <summary>NotAsked when the side has nobody awake or no living foe.</summary>
        private static Knows Ask(CharacterTeam side, IReadOnlyList<CharacterController> actors)
        {
            Knows best = Knows.NotAsked;
            foreach (CharacterController c in actors)
            {
                if (!InPlay(c) || c.Team != side || EncounterAwareness.IsUnconscious(c))
                    continue;
                LastKnownPositionTracker tracker = c.GetComponent<LastKnownPositionTracker>();
                foreach (CharacterController foe in actors)
                {
                    if (!InPlay(foe) || !TeamUtility.IsEnemy(c, foe))
                        continue;
                    if (tracker != null && tracker.StandsWhereBelieved(foe))
                        return Knows.ARightSquare;
                    Knows one = tracker != null && tracker.HasLastKnownPosition(foe) ? Knows.WrongSquaresOnly : Knows.NoSquare;
                    if (one > best)
                        best = one;
                }
            }
            return best;
        }

        public static void WriteRows(string runDir, IEnumerable<RoundRow> rows)
        {
            var sb = new StringBuilder("#id\tseed\trep\tround\tpartyAsked\tpartyNone\tpartyNoneRight\tenemyAsked\tenemyNone\tenemyNoneRight\n");
            foreach (RoundRow r in rows)
            {
                sb.Append(r.Id);
                foreach (int v in new[] { r.Seed, r.Rep, r.Round, r.PartyAsked, r.PartyNone, r.PartyNoneRight, r.EnemyAsked, r.EnemyNone, r.EnemyNoneRight })
                    sb.Append('\t').Append(v.ToString(CultureInfo.InvariantCulture));
                sb.Append('\n');
            }
            Json.WriteFileAtomic(Path.Combine(runDir, RowsFile), sb.ToString());
        }

        /// <summary>Reads a run's foe-squares.tsv back; null when the run has none (one from before batch 17 step 12).</summary>
        public static List<RoundRow> ReadRows(string runDir)
        {
            string path = Path.Combine(runDir, RowsFile);
            if (!File.Exists(path))
                return null;
            var rows = new List<RoundRow>();
            foreach (string line in File.ReadAllLines(path))
            {
                string[] f = line.Split('\t');
                if (line.StartsWith("#", StringComparison.Ordinal) || f.Length < 10)
                    continue;
                int I(int i) => int.Parse(f[i], CultureInfo.InvariantCulture);
                rows.Add(new RoundRow
                {
                    Id = f[0], Seed = I(1), Rep = I(2), Round = I(3),
                    PartyAsked = I(4), PartyNone = I(5), PartyNoneRight = I(6), EnemyAsked = I(7), EnemyNone = I(8), EnemyNoneRight = I(9)
                });
            }
            return rows;
        }

        /// <summary>
        /// The jobs counted (one whose count faulted has no rows), then the regular rounds and the surprise rounds: how many there were, and in how many a side remembered no foe's square
        /// ("none") or no right one ("noneRight") whenever it was asked ("whole") or at least once ("part", the whole ones included).
        /// </summary>
        public static JsonObj Aggregate(IReadOnlyList<RoundRow> rows)
            => new JsonObj().Set("jobs", rows.Select(r => (r.Id, r.Seed, r.Rep)).Distinct().Count())
                            .Set("rounds", Count(rows.Where(r => r.Round >= 1).ToList()))
                            .Set("surpriseRounds", Count(rows.Where(r => r.Round < 1).ToList()));

        private static JsonObj Count(IReadOnlyList<RoundRow> rows)
            => new JsonObj().Set("count", rows.Count)
                .Set("none", Split(rows, r => r.PartyNone, r => r.EnemyNone))
                .Set("noneRight", Split(rows, r => r.PartyNoneRight, r => r.EnemyNoneRight));

        private static JsonObj Split(IReadOnlyList<RoundRow> rows, Func<RoundRow, int> party, Func<RoundRow, int> enemy)
        {
            bool PartyWhole(RoundRow r) => r.PartyAsked > 0 && party(r) == r.PartyAsked;
            bool EnemyWhole(RoundRow r) => r.EnemyAsked > 0 && enemy(r) == r.EnemyAsked;
            return new JsonObj()
                .Set("partyWhole", rows.Count(PartyWhole)).Set("enemyWhole", rows.Count(EnemyWhole))
                .Set("eitherWhole", rows.Count(r => PartyWhole(r) || EnemyWhole(r)))
                .Set("partyPart", rows.Count(r => party(r) > 0)).Set("enemyPart", rows.Count(r => enemy(r) > 0))
                .Set("eitherPart", rows.Count(r => party(r) > 0 || enemy(r) > 0));
        }
    }
}
#endif
