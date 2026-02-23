using Accounting.Application.DTOs;

namespace Accounting.Application.Interfaces;

public interface IJournalEntryService
{
    Task<List<JournalEntryDto>> GetAllEntriesAsync(DateTime? from = null, DateTime? to = null, CancellationToken ct = default);
    Task<JournalEntryDto?> GetEntryByIdAsync(int id, CancellationToken ct = default);
    Task<JournalEntryDto> CreateEntryAsync(CreateJournalEntryDto dto, string createdBy, CancellationToken ct = default);
    Task<JournalEntryDto> PostEntryAsync(int id, string postedBy, CancellationToken ct = default);
    Task VoidEntryAsync(int id, CancellationToken ct = default);
    Task<string> GetNextEntryNumberAsync(CancellationToken ct = default);
}
