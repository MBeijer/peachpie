using Microsoft.CodeAnalysis;
using Pchp.CodeAnalysis.FlowAnalysis;
using Pchp.CodeAnalysis.Semantics;
using Peachpie.CodeAnalysis.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Pchp.CodeAnalysis.Symbols
{
    /// <summary>
    /// List of overloads for a function call.
    /// </summary>
    internal struct OverloadsList
    {
        /// <summary>
        /// Defines the scope of members visibility.
        /// Used to resolve visibility of called methods and accessed properties.
        /// </summary>
        public readonly struct VisibilityScope
        {
            /// <summary>
            /// The type scope if resolved.
            /// Can be <c>null</c> when outside of class or when scope is unknown in compile-time.
            /// </summary>
            public readonly NamedTypeSymbol Scope;

            /// <summary>
            /// Whether the scope can change.
            /// In result visibility of private and protected members may change in runtime. 
            /// </summary>
            public readonly bool ScopeIsDynamic;

            /// <summary>
            /// Builds the visibility scope.
            /// </summary>
            public VisibilityScope(NamedTypeSymbol self, SourceRoutineSymbol routine)
            {
                Scope = self;
                ScopeIsDynamic = self.IsTraitType() || routine is SourceLambdaSymbol || (routine?.IsGlobalScope == true);
            }
        }

        [Flags]
        public enum InvocationKindFlags
        {
            InstanceCall = 1,
            StaticCall = 2,

            New = InstanceCall,
        }

        private readonly MethodSymbol       _single;
        private readonly List<MethodSymbol> _methods;

        public OverloadsList(MethodSymbol method)
        {
            _single = method ?? throw ExceptionUtilities.ArgumentNull();
            _methods = default;
        }

        public OverloadsList(List<MethodSymbol> methods)
        {
            if (methods.Count == 1)
            {
                _single = methods[0];
                _methods = default;
            }
            else
            {
                _single = default;
                _methods = methods;
            }
        }

        /// <summary>
        /// Tries to resolve method in design time.
        /// </summary>
        /// <returns>
        /// Might return one of following:
        /// - resolved single <see cref="MethodSymbol"/>
        /// - <see cref="MissingMethodSymbol"/>
        /// - <see cref="AmbiguousMethodSymbol"/>
        /// - <see cref="InaccessibleMethodSymbol"/>
        /// </returns>
        public MethodSymbol/*!*/Resolve(TypeRefContext typeCtx, ImmutableArray<BoundArgument> args, VisibilityScope scope, InvocationKindFlags flags)
        {
            if (_single != null)
            {
                return IsAccessible(_single, scope)
                    ? RequiresRuntimeBinding(_single, scope)
                        ? new AmbiguousMethodSymbol([_single], false)
                        : _single
                    : new InaccessibleMethodSymbol([_single]);
            }

            if (_methods == null || _methods.Count == 0)
            {
                return new MissingMethodSymbol();
            }

            // see Pchp.Core.Dynamic.OverloadBinder

            // collect valid methods:
            var result = new List<MethodSymbol>(_methods.Where(MethodSymbolExtensions.IsValidMethod));

            // only visible methods:
            RemoveInaccessible(result, scope);

            // remove functions with no specified named parameters:
            for (var i = result.Count - 1; i >= 0; i--)
            {
                foreach (var arg in args)
                {
                    if (arg.ParameterName != null && result[i].Parameters.All(p => p.Name != arg.ParameterName))
                    {
                        // the named parameter does not exist in the method,
                        // it's not the matching overload
                        result.RemoveAt(i);
                        break;
                    }
                }
            }

            //
            if (result.Count == 0)
            {
                return new InaccessibleMethodSymbol(_methods.AsImmutable());
            }

            // if there are both instance and static methods,
            // take the right ones preferably:
            var statics = result.Count(m => m.IsStatic);
            if (statics > 0 && statics < result.Count)
            {
                if ((flags & InvocationKindFlags.StaticCall) == 0)
                {
                    result.RemoveAll(m => m.IsStatic);
                }
                
                if ((flags & InvocationKindFlags.InstanceCall) == 0)
                {
                    result.RemoveAll(m => !m.IsStatic);
                }
            }
            else
            {
                // otherwise,
                // PHP allows that static methods to be called non-statically and vice versa
                // let the compiler to deal with it
            }

            foreach (var method in result)
            {
                if (RequiresRuntimeBinding(method, scope))
                {
                    return new AmbiguousMethodSymbol(result.AsImmutable(), false);
                }
            }

            if (result.Count == 1)
            {
                return result[0];
            }

            // TODO: cost of args convert operation

            // by params count

            var result2 = new List<MethodSymbol>();

            foreach (var m in result)
            {
                var nmandatory = 0;
                var hasoptional = false;
                var hasparams = false;
                var match = true;
                var hasunpacking = false;

                var expectedparams = m.GetExpectedArguments(typeCtx);

                for (var i = 0; i < expectedparams.Count; i++)
                {
                    var p = expectedparams[i];

                    hasoptional |= p.DefaultValue != null;
                    hasparams |= p.IsVariadic;
                    if (!hasoptional && !hasparams) nmandatory++;

                    if (p.Index < args.Length)
                    {
                        hasunpacking |= args[p.Index].IsUnpacking;

                        // TODO: check args[i] is convertible to p.Type
                        var p_type = typeCtx.WithoutNull(p.Type);
                        var a_type = typeCtx.WithoutNull(args[p.Index].Value.TypeRefMask);

                        match &= a_type == p_type && !hasunpacking; // check types match (ignoring NULL flag)
                    }
                }

                //
                if ((args.Length >= nmandatory || hasunpacking) && (hasparams || args.Length <= expectedparams.Count))
                {
                    // TODO: this is naive implementation of overload resolution,
                    // make it properly using Conversion Cost
                    if (match && !hasparams)
                    {
                        return m;   // perfect match
                    }

                    //
                    result2.Add(m);
                }
            }

            //
            return (result2.Count == 1) ? result2[0] : new AmbiguousMethodSymbol(result.AsImmutable(), true);
        }

        // Called after PHP visibility filtering. PHP allows a parent to call
        // a protected method declared by a child. CLR family access only works
        // in the other direction, so let the PHP binder handle those calls.
        private static bool RequiresRuntimeBinding(MethodSymbol method, VisibilityScope scope)
        {
            if (method.DeclaredAccessibility == Accessibility.Public) return false;
            if (scope.ScopeIsDynamic) return true;

            return method.DeclaredAccessibility == Accessibility.Protected &&
                !scope.Scope.IsEqualToOrDerivedFrom(method.ContainingType);
        }

        /// <summary>
        /// Removes methods that are inaccessible for sure.
        /// </summary>
        private static void RemoveInaccessible(List<MethodSymbol> methods, VisibilityScope scope)
        {
            for (var i = methods.Count - 1; i >= 0; i--)
            {
                if (!IsAccessible(methods[i], scope))
                {
                    methods.RemoveAt(i);
                }
            }
        }

        private static bool IsAccessible(MethodSymbol m, VisibilityScope scope)
        {
            return (
                m.DeclaredAccessibility != Accessibility.ProtectedAndInternal && // C# 7.2 "private protected"
                m.DeclaredAccessibility != Accessibility.Internal && // "internal"
                (scope.ScopeIsDynamic || m.IsAccessible(scope.Scope)) &&  // method is accessible (or might be in runtime)
                !m.IsInitFieldsOnly &&    // method is not a special .ctor which is not accessible from user's code
                !m.IsPhpHidden // ignore [PhpHidden] methods
                );
        }
    }
}
