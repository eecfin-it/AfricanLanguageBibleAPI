namespace BibleApi.Models;

// ── Universal response envelope ───────────────────────────────────────────────

/// <summary>
/// Standard API envelope wrapping every response.
/// List endpoints include pagination fields; single-item endpoints use count=1, totalPages=1.
/// </summary>
public record ApiResponse<T>(
    T    Data,
    int  Count,
    long Total,
    int  Page,
    int  PageSize,
    int  TotalPages
);

// ── Entity DTOs ───────────────────────────────────────────────────────────────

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
    string               TranslationId,
    string               TranslationName,
    string               Language,
    string               Country,
    string               Book,
    string               BookCode,
    int                  Chapter,
    string               Testament,
    List<VerseDto>       Verses
);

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

/// <summary>A country that has at least one imported Bible translation.</summary>
public record CountryDto(
    string       Country,
    string       CountryCode,
    int          TranslationCount,
    List<string> Languages
);

/// <summary>A book available within a translation.</summary>
public record BookDto(
    string BookCode,
    string BookName,
    string Testament
);

// ── Error ─────────────────────────────────────────────────────────────────────

/// <summary>Standard error response.</summary>
public record ErrorDto(string Error);
