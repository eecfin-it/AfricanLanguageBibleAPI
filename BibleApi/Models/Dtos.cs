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
    bool         HasNT,
    string       Scope       // "Full Bible", "New Testament Only", "Old Testament Only"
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

/// <summary>A language with its available Bible translations in a country.</summary>
public record LanguageDto(
    string                     Language,
    string                     LanguageNative,
    string                     Country,
    string                     CountryCode,
    int                        TranslationCount,
    List<LanguageTranslationDto> Translations
);

/// <summary>A translation summary nested inside a LanguageDto.</summary>
public record LanguageTranslationDto(
    string TranslationId,
    string Name,
    string Scope        // "Full Bible", "New Testament Only", "Old Testament Only"
);

/// <summary>
/// One translation's passage — verses combined into a single readable text block.
/// Each verse is prefixed with its number: "1text 2text 3text…"
/// </summary>
public record BiblePassageDto(
    string TranslationId,
    string TranslationName,
    string Language,
    string LanguageNative,
    string Country,
    string CountryCode,
    string Book,
    string BookCode,
    int    Chapter,
    int    FromVerse,
    int    ToVerse,
    string Text,        // combined: "1… 2… 3…"
    string Testament
);

// ── Error ─────────────────────────────────────────────────────────────────────

/// <summary>Standard error response.</summary>
public record ErrorDto(string Error);
