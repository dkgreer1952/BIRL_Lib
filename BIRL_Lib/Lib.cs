using Google.Apis.Books.v1;
using Google.Apis.Services;
using System;
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.RegularExpressions;

namespace BIRL_Lib;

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

public static class StringOps
{
    public static string shortUser(string DomainUser)
    {
        return DomainUser[(DomainUser.LastIndexOf('\\') + 1)..].ToUpper();
    }
    public static string Alpha(string str)
    {
        return Regex.Replace(str, "[^a-zA-Z]", string.Empty);
    }
    public static string ReverseString(string str)
    {
        if (str.Length <= 1)
            return str;
        else
            return ReverseString(str[1..]) + str[0];
    }
    public static string CompactWhitespace(string s)
    {
        StringBuilder sb = new(s);

        CompactWhitespace(sb);

        return sb.ToString();
    }
    public static void CompactWhitespace(StringBuilder sb)
    {
        if (sb.Length == 0)
            return;

        // set [start] to first not-whitespace char or to sb.Length

        int start = 0;

        while (start < sb.Length)
        {
            if (char.IsWhiteSpace(sb[start]))
                start++;
            else
                break;
        }

        // if [sb] has only whitespaces, then return empty string

        if (start == sb.Length)
        {
            sb.Length = 0;
            return;
        }

        // set [end] to last not-whitespace char

        int end = sb.Length - 1;

        while (end >= 0)
        {
            if (char.IsWhiteSpace(sb[end]))
                end--;
            else
                break;
        }

        // compact string

        int dest = 0;
        bool previousIsWhitespace = false;

        for (int i = start; i <= end; i++)
        {
            if (!char.IsControl(sb[i]) && char.IsWhiteSpace(sb[i]))
            {
                if (!previousIsWhitespace)
                {
                    previousIsWhitespace = true;
                    sb[dest] = ' ';
                    dest++;
                }
            }
            else
            {
                previousIsWhitespace = false;
                sb[dest] = sb[i];
                dest++;
            }
        }

        sb.Length = dest;
    }

}

public class BookInfo
{
    public string Title { get; set; }
    public string[] Authors { get; set; }
    public string[] Genres { get; set; }
    public string Published { get; set; }
    public string ISBN { get; set; }
    public string Description { get; set; }
    public string Thumbnail { get; set; }
    public string PreviewLink { get; set; }
    public bool? IsEBook { get; set; }
}

//https://developers.google.com/resources/api-libraries/documentation/books/v1/csharp/latest/index.html
public static class BookService
{
    public static BookInfo[] SearchTitles(string AppName, string APIKey, string TitleMatch, out string error)
    {
        error = string.Empty;

        BooksService booksService = new(
            new BaseClientService.Initializer
            {
                ApplicationName = AppName,
                ApiKey = APIKey
            });

        try
        {
            var request = new VolumesResource.ListRequest(booksService, TitleMatch)
            {
                MaxResults = 40
            };
            var result = request.Execute();
            if (result != null && result.Items != null)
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

                    if (vol.VolumeInfo.IndustryIdentifiers != null)
                    {
                        int isbn = 0;

                        foreach (Google.Apis.Books.v1.Data.Volume.VolumeInfoData.IndustryIdentifiersData Identifier in vol.VolumeInfo.IndustryIdentifiers)
                        {
                            if (Identifier.Type == "ISBN_10" || Identifier.Type == "ISBN_13")
                            {
                                if (isbn == 0)
                                {
                                    arBooks[i].ISBN = Identifier.Identifier;
                                }
                                else
                                {
                                    arBooks[i].ISBN += ", " + Identifier.Identifier;
                                }

                                isbn++;
                            }
                        }
                    }

                    if (vol.VolumeInfo.Authors != null)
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


                    i++;

                }

                return arBooks;
            }
            else
                error = "No books found in library for title string: " + TitleMatch;
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }

        return null;
    }

    public static BookInfo[] SearchISBN(string AppName, string APIKey, string isbn, out string error)
    {
        error = string.Empty;
        BookInfo[] theBooks = null;

        BooksService booksService = new(
            new BaseClientService.Initializer
            {
                ApplicationName = AppName,
                ApiKey = APIKey
            });
        try
        {
            var request = new VolumesResource.ListRequest(booksService, "isbn:" + isbn);

            var result = request.Execute();
            if (result != null && result.Items != null)
            {

                theBooks = new BookInfo[result.Items.Count];
                int b = 0;

                foreach (var volume in result.Items)
                {
                    theBooks[b] = new()
                    {
                        Title = volume.VolumeInfo.Title
                    };
                  
                    if (volume.VolumeInfo.Subtitle != null && volume.VolumeInfo.Subtitle.Trim() != string.Empty)
                    {
                        theBooks[b].Title += "\n" + volume.VolumeInfo.Subtitle;
                    }

                    if (volume.VolumeInfo.Authors != null)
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

                    if (volume.VolumeInfo.Categories != null)
                    {
                        theBooks[b].Genres = new string[volume.VolumeInfo.Categories.Count];

                        int g = 0;

                        foreach (string genre in volume.VolumeInfo.Categories)
                        {
                            theBooks[b].Genres[g] += genre;
                            g++;
                        }
                    }
                    else theBooks[b].Genres = null;

                    theBooks[b].Published = volume.VolumeInfo.PublishedDate;
                    theBooks[b].PreviewLink = volume.VolumeInfo.PreviewLink?.Replace("http:", "https:");
                    theBooks[b].Thumbnail = volume.VolumeInfo.ImageLinks?.Thumbnail.Replace("http:", "https:");

                    if (theBooks[b].PreviewLink != null && theBooks[b].Thumbnail == null)
                    {
                        //Give the user a placeholder image to click on
                        theBooks[b].Thumbnail = @"https://books.google.com/googlebooks/images/no_cover_thumb.gif";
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
        catch (Exception ex)
        {
            error = ex.Message;
        }

        return theBooks;
    }
}
public static class ISBN
{

    public static string StripISBN(string ISBN)
    {
        return Regex.Replace(ISBN, @"^(?:ISBN(?:-1[03])?:?\ )|[-\ ]", "");
    }

    public static bool IsValid(string ISBN, out string errorCause)
    {
        bool bValid = false;
        errorCause = string.Empty;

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

        string pattern = @"^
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
                $";

        Regex regexISBN = new(pattern, RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace);

        if (ISBN != string.Empty)
        {
            if (regexISBN.IsMatch(ISBN))
            { //Begin check digit logic

                string dISBN = StripISBN(ISBN); ; //Strip down to only digits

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

                    check = 11 - (sum % 11);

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

                    check = 10 - (sum % 10);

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
