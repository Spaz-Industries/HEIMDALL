using Heimdall.Application;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Checks insertion boundaries and authored card identity after a drag move.</summary>
    public sealed class SummaryCardOrderTests
    {
        private static readonly string[] RecordingHeadings = ["FLT", "HOTASJ", "HOTAST", "RDR", "PTO", "MFD3", "ICP", "MFD1"];
        private static readonly string[] MovedHeadings = ["FLT", "HOTASJ", "HOTAST", "RDR", "PTO", "MFD1", "MFD3", "ICP"];
        private static readonly string[] MovedNumericHeadings = ["08", "07"];
        private static readonly string[] OriginalTexts = ["A", "B", "C"];
        #region BEGIN Public
        /// <summary>Moves upward, downward and to the end while descriptions and accents follow their card.</summary>
        [Theory]
        [InlineData(0, 3, "B,C,A")]
        [InlineData(2, 0, "C,A,B")]
        [InlineData(0, 2, "B,A,C")]
        [InlineData(2, 1, "A,C,B")]
        public void Moves_without_changing_card_content(int source, int insertion, string expected)
        {
            DcsModuleSummaryCard[] cards = [new("FLT", "A", "red") { SourceIndex = 0 },
                new("FLT", "B", "green") { SourceIndex = 1 }, new("MFD1", "C", "blue") { SourceIndex = 2 }];
            var moved = DcsSummaryCardOrder.Move(cards, source, insertion);
            Assert.Equal(expected.Split(','), moved.Select(x => x.Text));
            Assert.All(moved, card => {
                var original = cards.Single(x => x.Text == card.Text);
                Assert.Same(original, card);
                Assert.Equal(original.Key, card.Key);
                Assert.Equal(original.Accent, card.Accent);
                Assert.Equal(original.SourceIndex, card.SourceIndex);
            });
            Assert.Equal(OriginalTexts, cards.Select(x => x.Text));
        }

        /// <summary>Reproduces issue 430 using the eight authored headings from the user's recording.</summary>
        [Fact]
        public void Moving_MFD1_preserves_all_eight_authored_headings()
        {
            var headings = RecordingHeadings;
            var cards = headings.Select((heading, index) => new DcsModuleSummaryCard(heading, "Description " + heading, "cyan")
                { SourceIndex = index }).ToArray();
            var moved = DcsSummaryCardOrder.Move(cards, 7, 5);
            Assert.Equal(MovedHeadings, moved.Select(x => x.Key));
            Assert.All(moved, card => Assert.Same(cards[card.SourceIndex!.Value], card));
            var restored = DcsSummaryCardOrder.Move(moved, 5, 8);
            Assert.Equal(cards, restored);
            DcsModuleSummaryCard[] numeric = [new("07", "A", "red"), new("08", "B", "blue")];
            Assert.Equal(MovedNumericHeadings, DcsSummaryCardOrder.Move(numeric, 0, 2).Select(x => x.Key));
        }

        /// <summary>Drops immediately before/after the dragged card keep the exact original list.</summary>
        [Theory]
        [InlineData(0, 0)]
        [InlineData(0, 1)]
        [InlineData(1, 1)]
        [InlineData(1, 2)]
        public void Same_position_keeps_original_list(int source, int insertion)
        {
            DcsModuleSummaryCard[] cards = [new("Custom", "A", "red"), new("42", "B", "green")];
            Assert.Same(cards, DcsSummaryCardOrder.Move(cards, source, insertion));
        }

        /// <summary>Invalid coordinates do not mutate cards, and a single card can remain in place.</summary>
        [Fact]
        public void Rejects_invalid_indices_and_handles_single_card()
        {
            DcsModuleSummaryCard[] cards = [new("FLT", "A", "red")];
            Assert.Same(cards, DcsSummaryCardOrder.Move(cards, 0, 1));
            Assert.Throws<ArgumentNullException>(() => DcsSummaryCardOrder.Move(null!, 0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => DcsSummaryCardOrder.Move([], 0, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => DcsSummaryCardOrder.Move(cards, -1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => DcsSummaryCardOrder.Move(cards, 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => DcsSummaryCardOrder.Move(cards, 0, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => DcsSummaryCardOrder.Move(cards, 0, 2));
        }
        #endregion END Public
    }
}
