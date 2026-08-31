using Google.Apis.Books.v1;
using Google.Apis.Services;
using System;
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using System.Net;

namespace BIRL_Lib;

public record SplitStrType(string Span1, string Span2);
public record IsbnType(string Type, string Isbn);
public class ISBNValidator : ValidationAttribute
{
    protected override ValidationResult IsValid(object value, ValidationContext validationContext)
    {
        string Isbn = value as string;

        if (string.IsNullOrWhiteSpace(Isbn))
        {
            return ValidationResult.Success;
        }
        else if (ISBN.IsValid(Isbn, out string msg))
        {
            return ValidationResult.Success;
        }
        else
        {
            return new ValidationResult(msg);
        }
    }
}

public static partial class StringOps
{
    [GeneratedRegex("[“”]")]
    private static partial Regex RegexCurlyDoubleQuotes();

    [GeneratedRegex("[`‘’]")]
    private static partial Regex RegexCurlySingleQuotes();

    [GeneratedRegex("[^a-zA-Z]")]
    private static partial Regex RegexAlpha();

    [GeneratedRegex("[ \\a\\b\\e\\f\\v\\t]+")]
    private static partial Regex RegexWhitespace();

    //Parse out the content between ( and ), leaving off the parentheses
    [GeneratedRegex(@"(?:\()([^\)]*)([^\)]*)(?:\))(\s*and\s*rank\s*(=|[<->]|<=|>=)\s*\d*)?(.*)?$", RegexOptions.IgnoreCase, "en-US")]
    private static partial Regex RegexQuery();

    [GeneratedRegex(
        @"^
            (\s*                    #Consume leading whitespace
            (?<ids>[\d]+)           #Capture a number into group ids
            (?:[^\d<>/-]*)          #Match, but do not capture, any non-digit except <,>,/, or - repeatedly
            )+                      #Get any remaining numbers
            $                       #to end of line
            |                       #or...
            ^\s*                    #Consume leading whitespace
            (?<span1>[\d]+)         #Capture a number into group span1
            \s*[<>]\s*              #Consume whitepace, followed by < or > and more whitespace
            (?<span2>[\d]+)         #Capture another number into group span2
            .*$                     #Toss everything to the end of string"
            , RegexOptions.IgnorePatternWhitespace, "en-US"

        )]
    public static partial Regex RegexId();

    [GeneratedRegex(@"^\s*booklist\s+intersect\s*\((\s*['\-/&\s\d\w]+,?)+\).*$", RegexOptions.None, "en-US")]
    public static partial Regex RegexBooklistIntersect();

    [GeneratedRegex(@"^\s*booklist\s+in\s*\((\s*['\-/&\s\d\w]+,?)+\).*$", RegexOptions.None, "en-US")]
    public static partial Regex RegexBooklistIn();

    [GeneratedRegex(@"^\s*booklist\s+not\s+in\s*\((\s*['\-/&\s\d\w]+,?)+\).*$", RegexOptions.None, "en-US")]
    public static partial Regex RegexBooklistNotIn();

    [GeneratedRegex(@"^\s*genre\s+intersect\s*\((\s*['\-/&\s\d\w]+,?)+\).*$", RegexOptions.None, "en-US")]
    public static partial Regex RegexGenreIntersect();

    [GeneratedRegex(@"^\s*genre\s+in\s*\((\s*['\-/&\s\d\w]+,?)+\).*$", RegexOptions.None, "en-US")]
    public static partial Regex RegexGenreIn();

    [GeneratedRegex(@"^\s*genre\s+not\s+in\s*\((\s*['\-/&\s\d\w]+,?)+\).*$", RegexOptions.None, "en-US")]
    public static partial Regex RegexGenreNotIn();

    public static string shortUser(string DomainUser)
    {
        return DomainUser[(DomainUser.LastIndexOf('\\') + 1)..].ToUpper();
    }
    public static string Alpha(string str)
    {
        return RegexAlpha().Replace(str, string.Empty);
    }
    public static string ReverseString(string str)
    {
        StringBuilder sb = new();
        for (int i = str.Length - 1; i >= 0; i--)
        {
            sb.Append(str[i]);
        }

        return sb.ToString();
    }
    public static string CompactWhitespace(string s)
    {
        return RegexWhitespace().Replace(s, " ").Trim();
    }
    public static string Process(in string s)
    {
        //Remove excess whitespace
        //Replace curly single and double quotes with corresponding ASCII versions
        return RegexCurlyDoubleQuotes().Replace(RegexCurlySingleQuotes().Replace(CompactWhitespace(s), "'"), "\"");
    }

    //Expects an input string containing a substring of the form "(item1, item2, ...itemN) <optional suffix>"
    //Returns a tuple containing an array containing the items, and the optional suffix
    public static (string[] DelimitedItems, string Suffix, string RankQuery) ParseFilter(in string filter)
    {
        string[] arItems = null;
        string suffix = null;
        string rankquery = null;

        var theMatch = RegexQuery().Match(filter);

        if (theMatch.Success)
        {
            arItems = theMatch.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries);

            rankquery = theMatch.Groups[3].Value;

            suffix = theMatch.Groups[5].Value;
        }

        return (arItems, suffix, rankquery);
    }
    public static bool TrySplitStr(string instr, out SplitStrType result)
    {
        bool success = false;
        result = null;
        char[] Delims = ['<', '>'];

        if (!string.IsNullOrEmpty(instr))
        {
            string[] arStrs = instr.Split(Delims, StringSplitOptions.TrimEntries);

            if (success = (arStrs.Length > 1))
            {
                result = new(arStrs[0], arStrs[1]);
            }
        }

        return success;
    }
}

public class BookInfo
{
    public string Title { get; set; }
    public string[] Authors { get; set; }
    public string[] Genres { get; set; }
    public string Published { get; set; }
    public IsbnType[] Isbns { get; set; }
    public string Description { get; set; }
    public string Thumbnail { get; set; }
    public string PreviewLink { get; set; }
    public bool? IsEBook { get; set; }
}

//https://developers.google.com/resources/api-libraries/documentation/books/v1/csharp/latest/index.html

public interface IBookService
{
    BookInfo[] SearchTitles(string Title, string Author, out string error);
    BookInfo[] SearchISBN(string isbn, out string error);
}
public class BookService : IBookService, IDisposable
{
    private readonly BooksService _booksService;

    private readonly int _maxRetries;
    private readonly int _retryDelay;
    private bool disposed = false;
    public BookService(string AppName, string APIKey, int maxRetries = 3, int retryDelay = 3000)
    {
        _booksService = new BooksService(
            new BaseClientService.Initializer
            {
                ApplicationName = AppName,
                ApiKey = APIKey
            });

        _maxRetries = maxRetries;
        _retryDelay = retryDelay;  // Delay between retries in milliseconds
    }

    //intitle: Returns results where the text following this keyword is found in the title.
    //inauthor: Returns results where the text following this keyword is found in the author.
    //inpublisher: Returns results where the text following this keyword is found in the publisher.
    //subject: Returns results where the text following this keyword is listed in the category list of the volume.
    //isbn: Returns results where the text following this keyword is the ISBN number.
    //lccn: Returns results where the text following this keyword is the Library of Congress Control Number.
    //oclc: Returns results where the text following this keyword is the Online Computer Library Center number.

    public BookInfo[] SearchTitles(string Title, string Author, out string error)
    {
        error = string.Empty;

        StringBuilder sbSearch = new();

        if (!string.IsNullOrEmpty(Title))
            sbSearch.Append($"intitle:{Title.Trim()}");

        if (!string.IsNullOrEmpty(Author))
        {
            if (sbSearch.Length > 0)
                sbSearch.Append('+');

            sbSearch.Append($"inauthor:{Author.Trim()}");
        }

        int retries = 0;

        HttpStatusCode StatusCode;

        var request = new VolumesResource.ListRequest(_booksService, sbSearch.ToString())
        {
            MaxResults = 40
        };

        do
        {
            StatusCode = HttpStatusCode.OK;

            try
            {

                var result = request.Execute();
                if (result?.Items is not null)
                {
                    BookInfo[] arBooks = new BookInfo[result.Items.Count];

                    int i = 0;

                    foreach (Google.Apis.Books.v1.Data.Volume vol in result.Items) //Loop over the returned book matches
                    {
                        arBooks[i] = new BookInfo
                        {
                            Title = vol.VolumeInfo.Title,
                            Description = vol.VolumeInfo.Description,
                            Published = vol.VolumeInfo.PublishedDate,
                        };

                        if (vol.VolumeInfo.IndustryIdentifiers is not null)
                        {
                            arBooks[i].Isbns = new IsbnType[vol.VolumeInfo.IndustryIdentifiers.Count];

                            int isbn = 0;

                            foreach (Google.Apis.Books.v1.Data.Volume.VolumeInfoData.IndustryIdentifiersData Identifier in vol.VolumeInfo.IndustryIdentifiers)
                            {
                                arBooks[i].Isbns[isbn] = new(Identifier.Type, Identifier.Identifier);
                                isbn++;
                            }
                        }

                        if (vol.VolumeInfo.Authors is not null)
                        {
                            int a = 0;

                            arBooks[i].Authors = new string[vol.VolumeInfo.Authors.Count];

                            foreach (string author in vol.VolumeInfo.Authors)
                            {
                                arBooks[i].Authors[a] = author;
                                a++;
                            }
                        }
                        else arBooks[i].Authors = null;

                        arBooks[i].Thumbnail = vol.VolumeInfo?.ImageLinks?.Thumbnail;
                        arBooks[i].PreviewLink = vol.VolumeInfo == null ? string.Empty : vol.VolumeInfo.PreviewLink.Replace("http:", "https:");

                        if (!string.IsNullOrEmpty(vol.VolumeInfo.PreviewLink))
                        {
                            var paramsCollection = HttpUtility.ParseQueryString(vol.VolumeInfo.PreviewLink);

                            var GoogleId = paramsCollection["http://books.google.com/books?id"];
                            var GoogleTitle = vol.VolumeInfo.Title.Replace(" ", "_");

                            arBooks[i].PreviewLink = $"https://www.google.com/books/edition/{GoogleTitle}/{GoogleId}?hl=en";

                            if (string.IsNullOrEmpty(arBooks[i].Thumbnail))
                            {
                                //Give the user a placeholder image to click on
                                arBooks[i].Thumbnail = "https://books.google.com/googlebooks/images/no_cover_thumb.gif";
                            }
                        }


                        i++;

                    }

                    return arBooks;
                }
                else
                {
                    StringBuilder sb = new("No books found in library for: ");

                    if (!string.IsNullOrEmpty(Title))
                    {
                        sb.Append($"Title: {Title}");
                    }
                    if (!string.IsNullOrEmpty(Author))
                    {
                        if (!string.IsNullOrEmpty(Title))
                        {
                            sb.Append(", ");
                        }
                        sb.Append($"Author: {Author}");
                    }

                    error = sb.ToString();
                }
            }
            catch (Google.GoogleApiException gex)
            {
                StatusCode = gex.HttpStatusCode;
                error = gex.Message;
                Task.Delay(_retryDelay).Wait(); // Wait for the specified delay before retrying
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
        } while (StatusCode != HttpStatusCode.OK && ++retries < _maxRetries);

        return null;
    }

    public BookInfo[] SearchISBN(string isbn, out string error)
    {
        BookInfo[] theBooks = null;

        if (ISBN.IsValid(isbn, out error))
        {
            int retries = 0;

            HttpStatusCode StatusCode;

            var request = new VolumesResource.ListRequest(_booksService, "isbn:" + ISBN.StripISBN(isbn));

            do
            {
               StatusCode = HttpStatusCode.OK;

                try
                {
                    var result = request.Execute();
                    if (result?.Items is not null)
                    {

                        theBooks = new BookInfo[result.Items.Count];
                        int b = 0;

                        foreach (var volume in result.Items)
                        {
                            theBooks[b] = new()
                            {
                                Title = volume.VolumeInfo.Title
                            };

                            if (!string.IsNullOrEmpty(volume.VolumeInfo.Subtitle?.Trim()))
                            {
                                theBooks[b].Title += "\n" + volume.VolumeInfo.Subtitle;
                            }

                            if (volume.VolumeInfo.Authors is not null)
                            {
                                theBooks[b].Authors = new string[volume.VolumeInfo.Authors.Count];

                                int a = 0;

                                foreach (string author in volume.VolumeInfo.Authors)
                                {
                                    theBooks[b].Authors[a] = author;
                                    a++;
                                }
                            }
                            else theBooks[b].Authors = null;

                            theBooks[b].Description = volume.VolumeInfo.Description;

                            if (volume.VolumeInfo.Categories is not null)
                            {
                                theBooks[b].Genres = new string[volume.VolumeInfo.Categories.Count];

                                int g = 0;

                                foreach (string genre in volume.VolumeInfo.Categories)
                                {
                                    theBooks[b].Genres[g] = genre;
                                    g++;
                                }
                            }
                            else theBooks[b].Genres = null;

                            theBooks[b].Published = volume.VolumeInfo.PublishedDate;
                            theBooks[b].Thumbnail = volume.VolumeInfo.ImageLinks?.Thumbnail.Replace("http:", "https:");

                            if (!string.IsNullOrEmpty(volume.VolumeInfo.PreviewLink))
                            {
                                var paramsCollection = HttpUtility.ParseQueryString(volume.VolumeInfo.PreviewLink);

                                var GoogleId = paramsCollection["http://books.google.com/books?id"];
                                var GoogleTitle = volume.VolumeInfo.Title.Replace(" ", "_");

                                theBooks[b].PreviewLink = $"https://www.google.com/books/edition/{GoogleTitle}/{GoogleId}?hl=en";

                                if (string.IsNullOrEmpty(theBooks[b].Thumbnail))
                                {
                                    //Give the user a placeholder image to click on
                                    theBooks[b].Thumbnail = "https://books.google.com/googlebooks/images/no_cover_thumb.gif";
                                }
                            }

                            if (volume.VolumeInfo.IndustryIdentifiers is not null)
                            {
                                theBooks[b].Isbns = new IsbnType[volume.VolumeInfo.IndustryIdentifiers.Count];

                                int i = 0;

                                foreach (Google.Apis.Books.v1.Data.Volume.VolumeInfoData.IndustryIdentifiersData Identifier in volume.VolumeInfo.IndustryIdentifiers)
                                {
                                    theBooks[b].Isbns[i] = new(Identifier.Type, Identifier.Identifier);
                                    i++;
                                }
                            }

                            theBooks[b].IsEBook = volume.SaleInfo.IsEbook;

                            b++;
                        }
                    }
                    else
                    {
                        error = $"No books found in the Google library for ISBN: {isbn}";
                    }
                }
                catch(Google.GoogleApiException gex)
                {
                    StatusCode = gex.HttpStatusCode;
                    error = gex.Message;
                    Task.Delay(_retryDelay).Wait(); // Wait for the specified delay before retrying
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                }
            } while (StatusCode != HttpStatusCode.OK && ++retries < _maxRetries);
        }

        return theBooks;
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        // Check to see if Dispose has already been called.
        if (!disposed)
        {
            // If disposing equals true, dispose all managed
            // and unmanaged resources.
            if (disposing)
            {
                // Dispose managed resources.
                _booksService.Dispose();
            }

            // Note disposing has been done.
            disposed = true;
        }
    }

    ~BookService()
    { Dispose(false); }
}
public static partial class ISBN
{
    [GeneratedRegex("^(?:ISBN(?:-1[03])?:?\\ )|[-\\ ]", RegexOptions.IgnoreCase, "en-US")]
    private static partial Regex RegexStripISBN();

    [GeneratedRegex(
        @"^
                (?:ISBN(?:-1[03])?:?\ )?           #Optional ISBN/ISBN-10/ISBN-13 identifier.
                (?=                                #Basic format pre-checks (lookahead):
                        [0-9X]{10}$                #Require 10 digits/Xs (no separators).
                    |                              #Or:
                        (?=(?:[0-9]+[-\ ]){3})     #Require 3 separators
                        [-\ 0-9X]{13}$             #out of 13 characters total.
                    |                              #Or:
                       97[89][0-9]{10}$            #978/979 plus 10 digits (13 total).
                    |                              #Or:
                        (?=(?:[0-9]+[-\ ]){4})     #Require 4 separators
                        [-\ 0-9]{17}$              #out of 17 characters total.
                )                                  #End format pre-checks.
                (?:97[89][-\ ]?)?                  #Optional ISBN-13 prefix.
                [0-9]{1,5}[-\ ]?                   #1-5 digit group identifier.
                [0-9]+[-\ ]?[0-9]+[-\ ]?           #Publisher and title identifiers.
                [0-9X]                             #Check digit.
                $", RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace, "en-US"

        )]

    private static partial Regex RegexISBN();

    public static string StripISBN(string ISBN)
    {
        return RegexStripISBN().Replace(ISBN, "");
    }

    public static bool IsValid(string ISBN, out string errorCause)
    {
        bool bValid = false;
        errorCause = string.Empty;

        ISBN = ISBN.Trim();

        if (string.IsNullOrEmpty(ISBN))
        {
            return true;
        }

        /*Sample valid ISBN formats:
         * ISBN 978-0-596-52068-7
         * ISBN-13: 978-0-596-52068-7
         * 978-3-16-148410-0
         * ISBN-10 0-8129-7593-6
         * 978-0-525-52049-8
         * 978 0 596 52068 7
         * 9780596520687
         * 0-596-52068-9
         * 0-9752298-0-X
         * 9971-5-0210-0
        */

        if (ISBN != string.Empty)
        {
            if (RegexISBN().IsMatch(ISBN))
            { //Begin check digit logic

                string dISBN = StripISBN(ISBN);  //Strip down to only digits

                //strip off the last digit (check digit) and keep it in 'last'
                char last = dISBN[^1];
                dISBN = dISBN[0..^1];

                int sum = 0;
                int i;
                int check;
                char lastCheck;

                if (dISBN.Length == 9)
                {
                    //Compute the ISBN-10 check digit

                    string revISBN = StringOps.ReverseString(dISBN);

                    for (i = 0; i < 9; i++)
                        sum += (i + 2) * (revISBN[i] - '0');

                    check = 11 - sum % 11;

                    lastCheck = check switch
                    {
                        10 => 'X',
                        11 => '0',
                        _ => (char)(check + '0'),
                    };
                }
                else
                {
                    //Compute the ISBN-13 check digit
                    for (i = 0; i < dISBN.Length; i++)
                        sum += (i % 2 * 2 + 1) * (dISBN[i] - '0');

                    check = 10 - sum % 10;

                    lastCheck = check == 10 ? '0' : (char)(check + '0');
                }

                bValid = lastCheck == last; //Compare the computed check digit against the originally passed digit

                if (!bValid)
                    errorCause = $"Last ISBN digit should be '{lastCheck}'";

            }
            else
                errorCause = "Invalid ISBN format";
        }


        return bValid;
    }

}
