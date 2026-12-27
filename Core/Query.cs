// WireSensei by Taqieddin · GPL-3.0-only · See LICENSE and NOTICE.
using System;

namespace WireSensei
{
    /// <summary>
    /// Host-neutral parsed search query: an optional leading @context token
    /// plus the remaining search text. Hosts decide which components belong to
    /// each context; this type only records the syntax.
    /// </summary>
    internal sealed class QuerySyntax
    {
        /// <summary>Original query text, trimmed, for diagnostics.</summary>
        internal string Raw;
        /// <summary>Lower-case context alias without the leading @, or null.</summary>
        internal string Context;
        /// <summary>Text after the context token; may be empty.</summary>
        internal string Text;
    }

    /// <summary>
    /// Shared parser for WireSensei palette queries. The grammar is deliberately
    /// small and host-independent: a first token beginning with @ names a
    /// context filter, and all remaining text is the normal search query.
    /// GH2 and GH1 provide their own context membership and alias tables.
    /// </summary>
    internal static class QueryGrammar
    {
        /// <summary>
        /// Returns the leading whitespace-delimited token of a query (spaces or
        /// tabs), or an empty string for a blank query. Hosts use this so token
        /// checks stay whole-token: "@gr" must not swallow "@group1".
        /// </summary>
        internal static string FirstToken(string query)
        {
            var raw=(query??"").Trim();
            if(raw.Length==0)return "";
            int length=0;
            while(length<raw.Length && raw[length]!=' ' && raw[length]!='\t')length++;
            return raw.Substring(0,length);
        }

        /// <summary>True when the query's first whitespace-delimited token equals <paramref name="token"/>.</summary>
        internal static bool IsToken(string query,string token)
            =>string.Equals(FirstToken(query),token,StringComparison.OrdinalIgnoreCase);

        /// <summary>Returns the text after the leading whitespace-delimited token, trimmed.</summary>
        internal static string AfterToken(string query)
        {
            var raw=(query??"").Trim();
            int length=0;
            while(length<raw.Length && raw[length]!=' ' && raw[length]!='\t')length++;
            return raw.Length>length?raw.Substring(length).Trim():"";
        }

        /// <summary>
        /// Splits an optional leading @context token from the search text.
        /// Handles @cr, @tr, @pt, @da, optional colon prefixes such as @:fv,
        /// and context-only queries such as @cr with no following text.
        /// </summary>
        internal static QuerySyntax Parse(string query)
        {
            var raw=(query??"").Trim();
            if(raw.Length==0)return new QuerySyntax{Raw="",Text=""};
            // Split only the first whitespace-delimited token; the rest is
            // ordinary search text and may itself contain spaces or symbols.
            var firstLength=0;
            while(firstLength<raw.Length && raw[firstLength]!=' ' && raw[firstLength]!='\t')firstLength++;
            var first=raw.Substring(0,firstLength);
            var rest=raw.Length>firstLength?raw.Substring(firstLength).Trim():"";
            if(first.Length>1 && first[0]=='@')
            {
                var token=first.Substring(1).TrimStart(':').TrimEnd(':');
                if(token.Length>0)
                    return new QuerySyntax{Raw=raw,Context=token.ToLowerInvariant(),Text=rest};
            }
            return new QuerySyntax{Raw=raw,Context=null,Text=raw};
        }
    }
}
