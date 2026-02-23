namespace Accounting.Domain.Enums;

public enum TransactionStatus
{
    Draft = 0,
    Posted = 1,
    Voided = 2
}

public enum InvoiceStatus
{
    Draft = 0,
    Sent = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Overdue = 4,
    Voided = 5
}

public enum BillStatus
{
    Draft = 0,
    Received = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Overdue = 4,
    Voided = 5
}

public enum PaymentMethod
{
    Cash = 0,
    BankTransfer = 1,
    CreditCard = 2,
    Check = 3,
    Other = 4
}
