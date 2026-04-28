# LedgerLite Beginner Tutorial (From Scratch)

This guide is for a complete beginner.  
Follow it in order, and you will learn how to run LedgerLite, set up your first company, enter day-to-day transactions, and review reports.

---

## 1) What You Need Before You Start

- Windows, macOS, or Linux
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- PostgreSQL (local or hosted)
- A terminal (PowerShell is fine on Windows)

---

## 2) First-Time Setup

### Step 2.1: Open the project folder

```powershell
cd "C:\Users\boltu\Documents\Sites\Accounting"
```

### Step 2.2: Configure database connection

Open `src/Accounting.Web/appsettings.json` and update:

```json
"ConnectionStrings": {
  "DefaultConnection": "Host=localhost;Port=5432;Database=accounting_db;Username=postgres;Password=YOUR_PASSWORD"
}
```

### Step 2.3: Restore/build and apply migrations

```powershell
dotnet restore
dotnet build
dotnet tool install --global dotnet-ef
dotnet ef database update --project "src/Accounting.Infrastructure" --startup-project "src/Accounting.Web"
```

If EF tool is already installed, the install command may say it already exists. That is normal.

---

## 3) Start the App

```powershell
dotnet run --project "src/Accounting.Web/Accounting.Web.csproj"
```

Open the URL shown in terminal (usually `https://localhost:xxxx`).

For development with auto-reload:

```powershell
dotnet watch --project "src/Accounting.Web/Accounting.Web.csproj" run
```

---

## 4) Create Your First Account and Company

1. Open `/register`.
2. Enter:
   - your name
   - email
   - password
   - company name
   - tenant type
3. Submit registration.
4. You should land on the dashboard.

Expected result:
- Your own tenant/company is created.
- Your user role is Owner.
- Default chart of accounts is ready.

---

## 5) Use Getting Started (Recommended for Beginners)

1. Open **Getting Started** from the left menu.
2. Click **Load Sample Company**.
3. Complete tutorial steps one by one.
4. Use **Try it** buttons in each step.

Expected result:
- You can explore realistic data (customers, vendors, invoices, bills, journal entries).
- You can understand concepts with beginner language and behind-the-scenes sections.

Important:
- **Clear Sample Data** clears tutorial sample data for your tenant, not everyone globally.

---

## 6) Understand the Core Flow (Daily Accounting)

This is the practical workflow most small businesses follow:

1. Maintain Chart of Accounts
2. Create customers/vendors
3. Create invoices and bills
4. Record payments
5. Review reports

---

## 7) Chart of Accounts Basics

Open **Chart of Accounts**.

Account types:
- Asset: things you own (cash, receivables)
- Liability: things you owe (payables, taxes)
- Equity: owner stake
- Revenue: money earned
- Expense: money spent

Tip:
- Keep system accounts active (AR, AP, core cash/revenue/expense accounts).

---

## 8) Invoicing Walkthrough (Money Coming In)

1. Open **Invoices** -> create new invoice.
2. Select customer, issue/due date, and add one or more lines.
3. Add tax if needed.
4. Save invoice.
5. Send invoice (if email configured).
6. Record payment and choose the deposit account.

What happens behind the scenes:
- AR is debited for total invoice amount.
- Revenue is credited by selected line accounts.
- Sales tax is posted separately to tax liability.
- Payment debits chosen bank/cash account and credits AR.

---

## 9) Bills Walkthrough (Money Going Out)

1. Open **Bills** -> create new bill.
2. Select vendor, bill/due date, and add expense lines.
3. Add tax if needed.
4. Save bill and mark as received.
5. Record payment and choose payment account.

What happens behind the scenes:
- Expense side is debited (including tax impact per current rules).
- AP is credited for bill total.
- Bill payment debits AP and credits selected bank/cash account.

---

## 10) Journal Entries (Manual Adjustments)

Use **Journal Entries** when you need a manual accounting entry.

Rules:
- At least 2 lines
- Each line must be either debit or credit (not both)
- No negative amounts
- Total debits must equal total credits

If not balanced, LedgerLite blocks save and explains why.

---

## 11) Recurring Entries

Open **Recurring**.

Use for monthly rent, depreciation, accruals, and other repeated journals.

Recommended steps:
1. Create template
2. Set frequency/start date
3. Keep it active
4. Use run-now for testing

---

## 12) Reports You Should Use Weekly

Open **Reports** and review:

- Profit & Loss
- Balance Sheet
- Tax Reporting
- Trial Balance
- A/R Aging
- A/P Aging
- General Ledger

Use PDF export for client/shareable copies where available.

---

## 13) How to Read New Accountant Reports

### Trial Balance
- Debits and credits should match in total.
- If not, review recent journal postings.

### A/R Aging
- Shows unpaid customer invoices by age bucket.
- Old buckets mean collection action is needed.

### A/P Aging
- Shows unpaid vendor bills by age bucket.
- Use for payment prioritization and cash planning.

---

## 14) Budget Tracking and Reconciliation

### Budget Tracking
1. Create budget for revenue/expense account.
2. Set period and amount.
3. Compare budget vs actual variance.

### Bank Reconciliation
1. Choose bank/cash account.
2. Set date range.
3. Match statement items to ledger entries.

---

## 15) Team and Roles (Security)

Open **Settings -> Team**.

Role summary:
- Owner/Admin: full control
- Member: day-to-day accounting operations
- Viewer: read-only

Important:
- Write permissions are enforced on server side, not only hidden in UI.

---

## 16) Fiscal Period Close (Control)

When a period is closed:
- Posting into that date range is blocked.
- User receives a beginner-friendly message telling them to use an open date or request reopen.

Use this to protect finalized books.

---

## 17) Recommended First Week Checklist

Day 1:
- Register company
- Load sample company
- Complete Getting Started steps

Day 2:
- Create real customers/vendors
- Enter first invoice and bill

Day 3:
- Record one incoming and one outgoing payment
- Review AR/AP aging

Day 4:
- Review P&L and Balance Sheet
- Export PDFs

Day 5:
- Set one budget
- Create one recurring template

---

## 18) Troubleshooting (Most Common)

### App does not start
- Run:
  - `dotnet restore`
  - `dotnet build`
  - `dotnet run --project "src/Accounting.Web/Accounting.Web.csproj"`

### Database errors
- Recheck connection string in `appsettings.json`.
- Ensure PostgreSQL service is running.
- Run migration update command again.

### Cannot save a transaction
- Check validation message on screen.
- Verify dates, required fields, debit/credit balance, and account selection.
- If period is closed, use open date or ask owner/admin.

### Viewer cannot edit
- This is expected by design.
- Change user role in Team settings.

---

## 19) One-Line Beginner Rule

If you are unsure, use this order:

**Create transaction -> record payment -> check report -> export PDF**

That loop keeps your bookkeeping accurate and easy to verify.
