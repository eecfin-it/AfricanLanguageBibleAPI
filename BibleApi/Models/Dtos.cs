namespace BibleApi.Models;

// ── Verse responses ───────────────────────────────────────────────────────────

/// <summary>A single Bible verse with full translation and location metadata.</summary>
public record VerseDto(
    string TranslationId,
    string TranslationName,
    string Language,
    string Country,
    string CountryCode,
    string Book,
    string BookCode,
    int    Chapter,
    int    Verse,
    string Text,
    string Testament
);

/// <summary>All verses in one chapter.</summary>
public record ChapterDto(
    string         TranslationId,
    string         TranslationName,
    string         Language,
    string         Country,
    string         Book,
    string         BookCode,
    int            Chapter,
    string         Testament,
    int            VerseCount,
    IEnumerable<VerseDto> Verses
);

// ── Translation / catalog responses ──────────────────────────────────────────

/// <summary>Metadata for one Bible translation.</summary>
public record TranslationDto(
    string       TranslationId,
    string       Name,
    string       Language,
    string       LanguageNative,
    string       Country,
    string       CountryCode,
    int          TotalVerses,
    List<string> Books,
    bool         HasOT,
    bool         HasNT
);

/// <summary>Summary of a country's available Bible translations.</summary>
public record CountryDto(
    string       Country,
    string       CountryCode,
    int          TranslationCount,
    List<string> Languages,
    bool         HasData
);

/// <summary>A book available within a translation.</summary>
public record BookDto(
    string BookCode,
    string BookName,
    string Testament
);

// ── Search response ───────────────────────────────────────────────────────────

/// <summary>Paginated verse search results.</summary>
public record SearchResultDto(
    string                Query,
    string?               Translation,
    string?               Country,
    long                  Total,
    int                   Page,
    int                   PageSize,
    int                   TotalPages,
    IEnumerable<VerseDto> Results
);

// ── Error ─────────────────────────────────────────────────────────────────────

/// <summary>Standard error response.</summary>
public record ErrorDto(string Error);
