namespace Heimdall.Application
{
    /// <summary>Moves a summary card to an insertion boundary without changing its authored content.</summary>
    public static class DcsSummaryCardOrder
    {
        #region BEGIN Public
        /// <summary>Reorders without mutating the input, retaining each card's original metadata identity.</summary>
        /// <param name="cards">Current ordered form cards.</param>
        /// <param name="sourceIndex">Index of the dragged card.</param>
        /// <param name="insertionIndex">Boundary in the original list, from zero through Count.</param>
        /// <returns>Reordered cards, or the original list when the position is unchanged.</returns>
        public static IReadOnlyList<DcsModuleSummaryCard> Move(IReadOnlyList<DcsModuleSummaryCard> cards, int sourceIndex, int insertionIndex)
        {
            ArgumentNullException.ThrowIfNull(cards);
            if (sourceIndex < 0 || sourceIndex >= cards.Count)
                throw new ArgumentOutOfRangeException(nameof(sourceIndex));
            if (insertionIndex < 0 || insertionIndex > cards.Count)
                throw new ArgumentOutOfRangeException(nameof(insertionIndex));
            var destination = insertionIndex > sourceIndex ? insertionIndex - 1 : insertionIndex;
            if (destination == sourceIndex) return cards;
            var result = cards.ToList();
            var card = result[sourceIndex];
            result.RemoveAt(sourceIndex);
            result.Insert(destination, card);
            return result.ToArray();
        }
        #endregion END Public
    }
}
