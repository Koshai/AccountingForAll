# Manual QA Checklist (Pre-Release)

Use this checklist before each release to verify critical accounting workflows, validation, and reporting behavior.

- Release version: `__________________`
- Environment: `__________________`
- Tester: `__________________`
- Date: `__________________`

## Result Legend

- `PASS` = works as expected
- `FAIL` = defect found (log issue ID)
- `N/A` = not applicable this release

---

## 1) Auth and Access Control

| Check | Expected | Result | Notes / Issue ID |
|---|---|---|---|
| Register with valid inputs | Account and tenant created |  |  |
| Weak password rejected | Validation message shown |  |  |
| Confirm password mismatch rejected | Validation message shown |  |  |
| Missing required registration fields rejected | Validation message shown |  |  |
| Access protected route while logged out | Redirect/block to auth |  |  |
| Login with valid credentials | Dashboard loads |  |  |

---

## 2) Chart of Accounts

| Check | Expected | Result | Notes / Issue ID |
|---|---|---|---|
| Create valid account | Account saved |  |  |
| Duplicate account number | Blocked with clear error |  |  |
| Invalid parent account type pairing | Blocked with clear error |  |  |
| Deactivate system account | Blocked with clear error |  |  |

---

## 3) Journal Entries

| Check | Expected | Result | Notes / Issue ID |
|---|---|---|---|
| One-line entry | Blocked |  |  |
| Line with both debit and credit | Blocked |  |  |
| Line with neither debit nor credit | Blocked |  |  |
| Unbalanced totals | Blocked |  |  |
| Missing account on line | Blocked |  |  |
| Valid balanced entry save draft | Saved |  |  |
| Post valid draft entry | Posted |  |  |

---

## 4) Invoices

| Check | Expected | Result | Notes / Issue ID |
|---|---|---|---|
| Due date before issue date | Blocked |  |  |
| Line qty = 0 | Blocked |  |  |
| Negative unit price | Blocked |  |  |
| Discount greater than subtotal | Blocked |  |  |
| Missing customer | Blocked |  |  |
| Valid invoice save/send | Success |  |  |
| Record payment amount = 0 | Blocked |  |  |
| Record payment > balance | Blocked |  |  |
| Record payment future date | Blocked |  |  |
| Valid payment | Success and status updates |  |  |

---

## 5) Bills

| Check | Expected | Result | Notes / Issue ID |
|---|---|---|---|
| Due date before bill date | Blocked |  |  |
| Line qty = 0 | Blocked |  |  |
| Negative unit price | Blocked |  |  |
| Missing vendor | Blocked |  |  |
| Valid bill save | Success |  |  |
| Mark bill received | Success |  |  |
| Payment amount/date invalid | Blocked |  |  |
| Valid payment | Success and status updates |  |  |

---

## 6) Recurring Transactions

| Check | Expected | Result | Notes / Issue ID |
|---|---|---|---|
| Missing template name | Blocked |  |  |
| End date before start date | Blocked |  |  |
| Missing/invalid account in line | Blocked |  |  |
| Unbalanced template | Blocked |  |  |
| Valid template save | Success |  |  |
| Run now | Entry generated |  |  |
| Pause/resume/delete actions | Work correctly |  |  |

---

## 7) Reports and Date Validation

| Check | Expected | Result | Notes / Issue ID |
|---|---|---|---|
| Profit & Loss: from > to | Blocked |  |  |
| General Ledger: from > to | Blocked |  |  |
| Tax Reporting: from > to | Blocked |  |  |
| Budget Tracking filter: from > to | Blocked |  |  |
| Bank Reconciliation: from > to | Blocked |  |  |
| Profit & Loss valid range | Loads data |  |  |
| Balance Sheet as-of date | Loads data |  |  |
| General Ledger valid range + account | Loads data |  |  |
| Tax Reporting valid range | Loads data |  |  |

---

## 8) Bank Reconciliation

| Check | Expected | Result | Notes / Issue ID |
|---|---|---|---|
| Missing account/date inputs | Blocked |  |  |
| Valid reconciliation load | Transactions shown |  |  |
| Mark cleared transactions | Totals/difference update |  |  |
| Reconciliation exact match | Difference reaches 0 |  |  |

---

## 9) Budget Tracking

| Check | Expected | Result | Notes / Issue ID |
|---|---|---|---|
| Missing required fields | Blocked |  |  |
| End date before start date | Blocked |  |  |
| Negative budget amount | Blocked |  |  |
| Valid budget save | Success |  |  |
| Variance report refresh | Row and variance shown |  |  |

---

## 10) PDF Exports

| Check | Expected | Result | Notes / Issue ID |
|---|---|---|---|
| Invoice PDF | Downloads successfully |  |  |
| Bill PDF | Downloads successfully |  |  |
| Journal Entry PDF | Downloads successfully |  |  |
| Profit & Loss PDF | Downloads successfully |  |  |
| Balance Sheet PDF | Downloads successfully |  |  |
| General Ledger PDF | Downloads successfully |  |  |
| Customer Statement PDF | Downloads successfully |  |  |
| Invalid date/ID parameters | Safe user-facing error returned |  |  |

---

## Final Sign-Off

- Critical defects open (`High`): `_____`
- Major defects open (`Medium`): `_____`
- Minor defects open (`Low`): `_____`
- Ready for release? `Yes / No`
- QA sign-off name: `__________________`
- Product sign-off name: `__________________`
