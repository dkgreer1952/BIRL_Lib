using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.OpenApi;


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

    public static string ShortUser(string DomainUser)
    {
        return DomainUser[(DomainUser.LastIndexOf('\\') + 1)..].ToUpper();
    }
    public static string Alpha(string str)
    {
        return RegexAlpha().Replace(str, string.Empty);
    }
    public static string CompactWhitespace(string s)
    {
        return RegexWhitespace().Replace(s, " ").Trim();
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

        if (!instr.IsEmpty())
        {
            string[] arStrs = instr.Split(Delims, StringSplitOptions.TrimEntries);

            if (success = (arStrs.Length > 1))
            {
                result = new(arStrs[0], arStrs[1]);
            }
        }

        return success;
    }

    extension(string str)
    {
        public bool IsEmpty() => string.IsNullOrEmpty(str);

        public string CleanQuotes()
        {
            //Remove excess whitespace
            //Replace curly single and double quotes with corresponding ASCII versions
            return RegexCurlyDoubleQuotes().Replace(RegexCurlySingleQuotes().Replace(CompactWhitespace(str), "'"), "\"");
        }
    }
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

    private static string StripISBN(string ISBN)
    {
        return RegexStripISBN().Replace(ISBN, "");
    }

    private static string ReverseString(string str)
    {
        StringBuilder sb = new();
        for (int i = str.Length - 1; i >= 0; i--)
        {
            sb.Append(str[i]);
        }

        return sb.ToString();
    }

    public static bool IsValid(string ISBN, out string errorCause)
    {
        bool bValid = false;
        errorCause = string.Empty;

        ISBN = ISBN.Trim();

        if (ISBN.IsEmpty())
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

                    string revISBN = ReverseString(dISBN);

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

public interface IAPIService
{
    Task<string> GetApiPath(string apiName);
}
public class APIService : IAPIService
{
    Dictionary<string, string> _paths = [];


    public APIService([FromKeyedServices("v1")] IOpenApiDocumentProvider apiService)
    {
        InitializeAsync(apiService).Wait();
    }


    private async Task InitializeAsync(IOpenApiDocumentProvider apiService)
    {
        var _document = await apiService.GetOpenApiDocumentAsync();

        foreach (var path in _document.Paths)
        {
            foreach (var operation in path.Value.Operations)
            {
                _paths.Add(operation.Value.OperationId, path.Key);
            }
        }
    }
    public Task<string> GetApiPath(string apiName)
    {
        try
        {
            return Task.FromResult(_paths[apiName]);
        }
        catch (KeyNotFoundException)
        {
            throw new KeyNotFoundException($"Could not find a url for \"{apiName}\"");
        }
    }
}

