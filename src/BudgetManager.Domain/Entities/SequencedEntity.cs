namespace BudgetManager.Domain.Entities;

public abstract class SequencedEntity : Entity
{
    public int Sequence { get; internal set; }

    internal static void EnsureSequenceInRange(int sequence, int max)
    {
        if (sequence < 0 || sequence > max)
        {
            throw new DomainException($"The sequence must be between 0 and {max}.");
        }
    }

    internal static void Renumber(IEnumerable<SequencedEntity> items)
    {
        var sequence = 0;
        foreach (var item in items)
        {
            item.Sequence = sequence++;
        }
    }
}
