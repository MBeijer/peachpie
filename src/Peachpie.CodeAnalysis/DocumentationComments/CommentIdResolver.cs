using Microsoft.CodeAnalysis;
using Pchp.CodeAnalysis.Symbols;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Pchp.CodeAnalysis.DocumentationComments
{
    internal static class CommentIdResolver
    {
        public static string GetId(Symbol symbol)
        {
            if (symbol is MethodSymbol) return GetId((MethodSymbol)symbol);
            if (symbol is TypeSymbol) return GetId((TypeSymbol)symbol);
            if (symbol is FieldSymbol) return GetId((FieldSymbol)symbol);

            return null;
        }

        public static string GetId(TypeSymbol type) => "T:" + TypeId(type);

        public static string GetId(MethodSymbol routine) => "M:" + TypeId(routine.ContainingType) + "." + MethodSignatureId(routine);

        public static string GetId(FieldSymbol field) => "F:" + TypeId(field.ContainingType) + "." + GetEscapedMetadataName(field.MetadataName);

        private static string TypeId(TypeSymbol type)
        {
            string id;

            if (type is ArrayTypeSymbol)
            {
                var arrtype = (ArrayTypeSymbol)type;
                id = TypeId(arrtype.ElementType) + "[]";  // TODO: MDSize
            }
            else if (type.IsTypeParameter())
            {
                id = type.MetadataName;
            }
            else if (type.ContainingType != null) // nested type
            {
                id = TypeId(type.ContainingType) + "." + TypeNameId(type);
            }
            else
            {
                var ns = ((NamedTypeSymbol)type.OriginalDefinition).NamespaceName.Replace("<", "&lt;").Replace(">", "&gt;");
                var name = TypeNameId(type);

                id = string.IsNullOrEmpty(ns) ? name : (ns + "." + name);
            }

            //
            return id;
        }

        private static string TypeNameId(TypeSymbol type)
        {
            var name = GetEscapedMetadataName(type.MetadataName);

            if (type is NamedTypeSymbol ntype && ntype.Arity > 0)
            {
                if (ntype.TypeSubstitution == null)
                {
                    // name`N
                    name = name + "`" + ntype.Arity;
                }
                else
                {
                    // name{t1, t2, ..}
                    name = name + "{" + string.Join(",", ntype.TypeArguments.Select(TypeId)) + "}";
                }
            }

            return name;
        }

        private static string MethodSignatureId(MethodSymbol routine)
        {
            var builder = new StringBuilder();

            builder.Append(GetEscapedMetadataName(routine.MetadataName));
            AppendParameters(routine.Parameters, routine.IsVararg, builder);

            return builder.ToString();
        }

        private static void AppendParameters(ImmutableArray<ParameterSymbol> parameters, bool isVararg, StringBuilder builder)
        {
            if (parameters.IsDefaultOrEmpty)
            {
                return; // no parameters do not even have "()"
            }

            builder.Append('(');
            var needsComma = false;

            foreach (var parameter in parameters)
            {
                if (needsComma)
                {
                    builder.Append(',');
                }

                builder.Append(TypeId(parameter.Type));

                // ref and out params are suffixed with @
                if (parameter.RefKind != RefKind.None)
                {
                    builder.Append('@');
                }

                needsComma = true;
            }

            if (isVararg && needsComma)
            {
                builder.Append(',');
            }

            builder.Append(')');
        }

        private static string GetEscapedMetadataName(string metadataName)
        {
            var colonColonIndex = metadataName.IndexOf("::", StringComparison.Ordinal);
            var startIndex = colonColonIndex < 0 ? 0 : colonColonIndex + 2;

            return metadataName.Substring(startIndex, metadataName.Length - startIndex)
                .Replace('.', '#')
                .Replace('<', '{')
                .Replace('>', '}');
        }
    }
}
