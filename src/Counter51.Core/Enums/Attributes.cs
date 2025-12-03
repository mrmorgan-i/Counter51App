namespace Counter51.Core.Enums;

// COUNTER 5.1 Data Types
public static class DataTypes
{
    public const string Article = "Article";
    public const string Book = "Book";
    public const string BookSegment = "Book_Segment";
    public const string Database = "Database";
    public const string Dataset = "Dataset";
    public const string Journal = "Journal";
    public const string Multimedia = "Multimedia";
    public const string NewspaperOrNewsletter = "Newspaper_or_Newsletter";
    public const string Other = "Other";
    public const string Platform = "Platform";
    public const string Report = "Report";
    public const string RepositoryItem = "Repository_Item";
    public const string ThesisOrDissertation = "Thesis_or_Dissertation";

    public static readonly string[] All =
    [
        Article, Book, BookSegment, Database, Dataset, Journal, Multimedia,
        NewspaperOrNewsletter, Other, Platform, Report, RepositoryItem, ThesisOrDissertation
    ];
}

// COUNTER 5.1 Access Types
public static class AccessTypes
{
    public const string Controlled = "Controlled";
    public const string OAGold = "OA_Gold";
    public const string OADiamond = "OA_Diamond";
    public const string FreeToRead = "Free_To_Read";

    public static readonly string[] All = [Controlled, OAGold, OADiamond, FreeToRead];
}

// COUNTER 5.1 Access Methods
public static class AccessMethods
{
    public const string Regular = "Regular";
    public const string TDM = "TDM";

    public static readonly string[] All = [Regular, TDM];
}

// COUNTER 5.1 Section Types (for Title Reports)
public static class SectionTypes
{
    public const string Article = "Article";
    public const string Book = "Book";
    public const string Chapter = "Chapter";
    public const string Section = "Section";
    public const string Other = "Other";

    public static readonly string[] All = [Article, Book, Chapter, Section, Other];
}

