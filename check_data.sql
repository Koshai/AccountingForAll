SELECT 'Tenants' as tbl, COUNT(*) FROM "Tenants"
UNION ALL SELECT 'Accounts', COUNT(*) FROM "Accounts"
UNION ALL SELECT 'Customers', COUNT(*) FROM "Customers"
UNION ALL SELECT 'Vendors', COUNT(*) FROM "Vendors"
UNION ALL SELECT 'Invoices', COUNT(*) FROM "Invoices"
UNION ALL SELECT 'Bills', COUNT(*) FROM "Bills"
UNION ALL SELECT 'JournalEntries', COUNT(*) FROM "JournalEntries"
UNION ALL SELECT 'JournalEntryLines', COUNT(*) FROM "JournalEntryLines"
UNION ALL SELECT 'Payments', COUNT(*) FROM "Payments";

SELECT "EntryNumber", "Description", "Status", "EntryDate" FROM "JournalEntries" ORDER BY "EntryNumber";

SELECT "InvoiceNumber", "Status", "TotalAmount", "AmountPaid" FROM "Invoices" ORDER BY "InvoiceNumber";

SELECT "BillNumber", "Status", "TotalAmount", "AmountPaid" FROM "Bills" ORDER BY "BillNumber";

SELECT "Name" FROM "Customers" ORDER BY "Name";

SELECT "Name" FROM "Vendors" ORDER BY "Name";

SELECT "PaymentNumber", "Amount", "PaymentMethod" FROM "Payments" ORDER BY "PaymentNumber";
