namespace Accounting.Domain.Enums;

public enum RecurringTransactionType
{
    JournalEntry = 1
}

public enum RecurringFrequency
{
    Weekly = 1,
    Monthly = 2,
    Quarterly = 3,
    Yearly = 4
}

public enum RecurringStatus
{
    Active = 1,
    Paused = 2,
    Completed = 3
}
