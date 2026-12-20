using Pchp.Core.Utilities;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Pchp.Core
{
    partial class Context
    {
        /// <summary>
        /// Helper generic class holding an app static index.
        /// </summary>
        /// <typeparam name="T">Type of object kept as context static.</typeparam>
        private static class ScriptIndexHolder<T>
        {
            /// <summary>
            /// Index of the main script contained in type <typeparamref name="T"/>.
            /// The value is indexed by its file path (scripts with the same path will have the same ID).
            /// The index is zero-based.
            /// </summary>
            public static int Index { get; } = ScriptsMap.GetScriptIndex(typeof(T));
        }

        /// <summary>
        /// Signature of the scripts main method.
        /// </summary>
        /// <param name="ctx">Reference to current context. Cannot be <c>null</c>.</param>
        /// <param name="locals">Reference to variables scope. Cannot be <c>null</c>. Can refer to either globals or new array locals.</param>
        /// <param name="this">Reference to self in case the script is called within an instance method.</param>
        /// <param name="self">Reference to current class context.</param>
        /// <returns>Result of the main method call.</returns>
        public delegate PhpValue MainDelegate(Context ctx, PhpArray locals, object @this, RuntimeTypeHandle self);

        /// <summary>
        /// Script descriptor.
        /// </summary>
        [DebuggerDisplay("{Index}: {Path,nq}")]
        [DebuggerNonUserCode]
        public readonly struct ScriptInfo : IScript
        {
            /// <summary>
            /// Undefined script.
            /// </summary>
            public static ScriptInfo Empty => default(ScriptInfo);

            /// <summary>
            /// Compiler generated type containing reflection and entry information.
            /// </summary>
            public const string ScriptTypeName = "<Script>";

            /// <summary>
            /// Whether the script is defined.
            /// </summary>
            public bool IsValid => this.MainMethod != null;

            /// <summary>
            /// Internal ID.
            /// Index to the internal array of compiled scripts.
            /// </summary>
            readonly public int Index;

            /// <summary>
            /// Script path, relative to the <see cref="Context.RootPath"/>.
            /// </summary>
            readonly public string Path;

            /// <summary>
            /// Emtry method (main method) of the script.
            /// </summary>
            private readonly MainDelegate MainMethod;

            private readonly byte[] _contents;

            /// <summary>Size in bytes of the optional file representation.</summary>
            public int FileSize => _contents?.Length ?? 0;

            /// <summary>Opens the registered file representation, or returns null when none was provided.</summary>
            public Stream OpenRead() => _contents == null ? null : new MemoryStream(_contents, writable: false);

            /// <summary>
            /// Gets the type containing the <see cref="MainMethod"/>.
            /// </summary>
            /// <returns>The type or <c>null</c>.</returns>
            internal Type GetScriptType()
            {
                return MainMethod != null ? MainMethod.Method.DeclaringType : null;
            }

            public static MainDelegate CreateMain(Type script)
            {
                var mainmethod =
                    script.GetMethod(Reflection.ReflectionUtils.GlobalCodeMethodName + "`0") ?? // generated wrapper that always returns PhpValue
                    script.GetMethod(Reflection.ReflectionUtils.GlobalCodeMethodName);          // if there is no generated wrapper, Main itself returns PhpValue

                Debug.Assert(mainmethod != null);
                Debug.Assert(mainmethod.ReturnType == typeof(PhpValue));

                return (MainDelegate)mainmethod.CreateDelegate(typeof(MainDelegate));
            }

            /// <summary>
            /// Runs the script.
            /// </summary>
            [DebuggerNonUserCode, DebuggerStepThrough]
            public PhpValue Evaluate(Context ctx, PhpArray locals, object @this, RuntimeTypeHandle self = default(RuntimeTypeHandle))
            {
                if (!IsValid) throw new InvalidOperationException();
                return this.MainMethod(ctx, locals, @this, self);
            }

            /// <summary>
            /// Resolves global function handle(s).
            /// </summary>
            public IEnumerable<MethodInfo> GetGlobalRoutineHandle(string name)
            {
                throw new NotSupportedException();
            }

            public ScriptInfo(int index, string path, Type script)
                : this(index, path, CreateMain(script))
            {
            }

            internal ScriptInfo(int index, string path, MainDelegate method, byte[] contents = null)
            {
                Index = index;
                Path = path;
                MainMethod = method;
                _contents = contents;
            }
        }

        /// <summary>
        /// Manages map of known scripts and bit array of already included.
        /// </summary>
        protected struct ScriptsMap
        {
            /// <summary>
            /// Mask of script indexes that has been included.
            /// </summary>
            private ElasticBitArray/*!*/_included;

            /// <summary>
            /// Maps script paths to their id.
            /// </summary>
            private static readonly Dictionary<string, int> s_scriptsMap = new Dictionary<string, int>(128, CurrentPlatform.PathComparer);
            private static readonly Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> s_scriptPaths =
                s_scriptsMap.GetAlternateLookup<ReadOnlySpan<char>>();

            /// <summary>
            /// Set of script directories and contained script ids.
            /// </summary>
            private static readonly Dictionary<string, List<int>> s_dirsMap = new Dictionary<string, List<int>>(32, CurrentPlatform.PathComparer);
            private static readonly Dictionary<string, List<int>>.AlternateLookup<ReadOnlySpan<char>> s_directoryPaths =
                s_dirsMap.GetAlternateLookup<ReadOnlySpan<char>>();

            /// <summary>
            /// <see cref="s_scriptsMap"/> and <see cref="s_dirsMap"/> lock.
            /// </summary>
            private static readonly ReaderWriterLockSlim s_lock = new ReaderWriterLockSlim(LockRecursionPolicy.NoRecursion);

            /// <summary>
            /// Scripts marked as to be autoloaded.
            /// </summary>
            private static readonly List<ScriptInfo> s_autoloadfiles = new List<ScriptInfo>();

            /// <summary>
            /// Scripts descriptors corresponding to id.
            /// </summary>
            private static ScriptInfo[] s_scripts = new ScriptInfo[64];

            /// <summary>
            /// Initialize the <see cref="ScriptsMap"/>.
            /// </summary>
            public static ScriptsMap Create()
            {
                return new ScriptsMap
                {
                    _included = new ElasticBitArray(s_scriptsMap.Count),
                };
            }

            /// <summary>
            /// Invokes scripts marked as to be autoloaded.
            /// </summary>
            public static void AutoloadFiles(Context ctx)
            {
                var files = s_autoloadfiles;
                for (var i = 0; i < files.Count; i++)
                {
                    var script = files[i];

                    // require_once() semantic:
                    if (!ctx._scripts.IsIncluded(script.Index))
                    {
                        script.Evaluate(ctx, ctx.Globals, @this: null);
                    }
                }
            }

            /// <summary>
            /// Sets the script to be autoloaded before request starts.
            /// </summary>
            public static void AddAutoload(ScriptInfo script)
            {
                Debug.Assert(script.IsValid);
                if (s_autoloadfiles.All(x => x.Index != script.Index))
                {
                    s_autoloadfiles.Add(script);
                }
            }

            private static void AddToMapNoLock(string path, int index)
            {
                // remember script {name : index}

                s_scriptsMap[path] = index;

                // fast directory name:
                var slash = path.LastIndexOf(CurrentPlatform.DirectorySeparator);
                var dir = (slash > 0) ? path.Remove(slash) : string.Empty;

                // add to directory map {dir : ids[]}

                if (!s_dirsMap.TryGetValue(dir, out var ids))
                {
                    s_dirsMap.Add(dir, ids = new List<int>());
                }

                ids.Add(index);
            }

            private static void DeclareScript(ScriptInfo script)
            {
                Debug.Assert(script.Index >= 0);

                if (script.Index >= s_scripts.Length)
                {
                    Array.Resize(ref s_scripts, (script.Index + 1) * 2);
                }

                s_scripts[script.Index] = script;
            }

            /// <summary>
            /// Associates path with an ID.
            /// Does not declare the script within <see cref="s_scripts"/>.
            /// </summary>
            private static int EnsureScriptIndex(ref string path)
            {
                int index;

                path = NormalizeSlashes(path);

                s_lock.EnterUpgradeableReadLock();
                try
                {
                    if (!s_scriptsMap.TryGetValue(path, out index))
                    {
                        s_lock.EnterWriteLock();
                        try
                        {
                            if (!s_scriptsMap.TryGetValue(path, out index))
                            {
                                index = s_scriptsMap.Count;
                                AddToMapNoLock(path, index);
                            }
                        }
                        finally
                        {
                            s_lock.ExitWriteLock();
                        }
                    }
                }
                finally
                {
                    s_lock.ExitUpgradeableReadLock();
                }

                return index;
            }

            public static ScriptInfo DeclareScript(string path, Type script)
            {
                var index = EnsureScriptIndex(ref path);
                var info = new ScriptInfo(index, path, script);
                DeclareScript(info);
                return info;
            }

            public static ScriptInfo DeclareScript(string path, MainDelegate main, byte[] contents = null)
            {
                if (main == null) throw new ArgumentNullException(nameof(main));
                var index = EnsureScriptIndex(ref path);
                var info = new ScriptInfo(index, path, (ctx, locals, instance, self) =>
                {
                    // Delegate scripts have no compiler-generated OnInclude<TScript> prologue.
                    // Mark entry before calling user code so recursive include_once also works.
                    ElasticBitArray.SetTrue(ref ctx._scripts._included, index);
                    return main(ctx, locals, instance, self);
                }, contents);
                DeclareScript(info);
                return info;
            }

            private static string NormalizeSlashes(string path) => CurrentPlatform.NormalizeSlashes(path);

            public static void SetIncluded<TScript>(ref ScriptsMap scripts) => ElasticBitArray.SetTrue(ref scripts._included, ScriptIndexHolder<TScript>.Index);

            public bool IsIncluded<TScript>() => IsIncluded(ScriptIndexHolder<TScript>.Index);

            internal bool IsIncluded(ScriptInfo script) => script.IsValid && IsIncluded(script.Index);

            internal bool IsIncluded(int index) => _included[index];

            public static ScriptInfo GetScript<TScript>()
            {
                return s_scripts[ScriptIndexHolder<TScript>.Index];
            }

            public static ScriptInfo GetDeclaredScript(string path) => GetDeclaredScript(path.AsSpan());

            public static ScriptInfo GetDeclaredScript(ReadOnlySpan<char> path)
            {
                if (path.IsEmpty)
                {
                    return default;
                }

                // trim leading slash
                if (path[0].IsDirectorySeparator())
                {
                    path = path[1..];
                }

                // Rooted includes already have normalized separators. Keep the
                // relative slice on the stack instead of allocating a substring.
                if (path.Contains(CurrentPlatform.AltDirectorySeparator))
                {
                    path = NormalizeSlashes(path.ToString());
                }

                s_lock.EnterReadLock();
                try
                {
                    return s_scriptPaths.TryGetValue(path, out var index)
                        ? s_scripts[index]
                        : default;
                }
                finally
                {
                    s_lock.ExitReadLock();
                }
            }

            internal static int GetScriptIndex(Type script)
            {
                var attr = Reflection.ReflectionUtils.GetScriptAttribute(script);
                Debug.Assert(attr != null);

                var path = (attr != null)
                    ? attr.Path
                    : $"?{s_scriptsMap.Count}"; // note: should not happen, see assertion above

                return DeclareScript(path, script).Index;
            }

            /// <summary>
            /// Resolves script corresponding to given parameters.
            /// </summary>
            /// <param name="path">Requested script path, absolute or relative in PHP manner.</param>
            /// <param name="root_path">The application root path. All scripts are relative to this directory.</param>
            /// <param name="include_path">List of include paths (absolute or relative) to search in. Can be <c>null</c>.</param>
            /// <param name="working_dir">Current working directory to search in after <paramref name="include_path"/>. Also <c>.</c> and <c>..</c> are relative to this directory.</param>
            /// <param name="script_dir">The directory of the currently executing script. Normalized. Can be <c>null</c>. Is relative to <paramref name="root_path"/>.</param>
            /// <returns>Script descriptor or empty an invalid script in case path inclusion cannot be resolved.</returns>
            public static ScriptInfo ResolveInclude(string path, string root_path, string[] include_path, string working_dir, string script_dir)
            {
                // check arguments
                Debug.Assert(root_path != null);

                ScriptInfo script = default; // invalid

                if (string.IsNullOrEmpty(path))
                {
                    return script;
                }

                // 0. rooted path -> resolved
                if (Path.IsPathRooted(path))
                {
                    // normalize, check it is within root_path
                    path = NormalizeSlashes(Path.GetFullPath(path));
                    if (path.Length > root_path.Length && path.StartsWith(root_path, CurrentPlatform.PathStringComparison) &&
                        (path[root_path.Length] == CurrentPlatform.DirectorySeparator || Path.EndsInDirectorySeparator(root_path)))
                    {
                        // GetDeclaredScript strips a leading separator if present.
                        script = GetDeclaredScript(path.AsSpan(root_path.Length));
                    }

                    return script;
                }

                // 1. ".." or "." are always relative to working_dir -> resolved
                if (path[0] == '.' && path.Length >= 2)
                {
                    // ./
                    if (PathUtils.IsDirectorySeparator(path[1]))
                    {
                        return ResolveRelativeScript(working_dir, path[2..], root_path, working_dir);
                    }
                    // ../
                    if (path[1] == '.' && path.Length >= 3 && PathUtils.IsDirectorySeparator(path[2]))
                    {
                        return ResolveRelativeScript(Path.GetDirectoryName(working_dir), path[3..], root_path, working_dir);
                    }
                }

                // 2. repeat for combinations with include_path
                if (include_path != null)
                {
                    for (var i = 0; i < include_path.Length; i++)
                    {
                        script = ResolveRelativeScript(include_path[i], path, root_path, working_dir);
                        if (script.IsValid) return script;
                    }
                }

                // 3. working_dir
                script = ResolveRelativeScript(working_dir, path, root_path, working_dir);
                if (script.IsValid) return script;

                // 4. script_dir
                if (script_dir != null)
                {
                    script = ResolveInclude(Path.Combine(root_path, script_dir, path), root_path, null, null, null);
                }

                //
                return script;
            }

            private static ScriptInfo ResolveRelativeScript(string path1, string path2, string root_path, string working_dir)
            {
                return string.IsNullOrEmpty(path1)
                    ? default(ScriptInfo)
                    : ResolveInclude(Path.Combine(path1, path2), root_path, null, working_dir, null);
            }

            /// <summary>
            /// Gets enumeration of scripts that were included in current context.
            /// </summary>
            public IEnumerable<ScriptInfo> GetIncludedScripts()
            {
                for (var i = 0; i < s_scriptsMap.Count; i++)
                {
                    if (IsIncluded(i))
                    {
                        yield return s_scripts[i];
                    }
                }
            }

            /// <summary>
            /// Looks up a directory by absolute or application-relative path.
            /// </summary>
            internal static bool TryGetDirectory(string root, string path, bool enumerate, out ScriptInfo[] scripts)
            {
                scripts = Array.Empty<ScriptInfo>();
                var relative = path.AsSpan();
                if (!string.IsNullOrEmpty(root) && path.StartsWith(root, CurrentPlatform.PathStringComparison))
                {
                    relative = relative[root.Length..];
                    if (!relative.IsEmpty && !Path.EndsInDirectorySeparator(root))
                    {
                        if (relative[0] != CurrentPlatform.DirectorySeparator) return false;
                        relative = relative[1..];
                    }
                }

                s_lock.EnterReadLock();
                try
                {
                    if (!s_directoryPaths.TryGetValue(relative, out var ids)) return false;
                    if (enumerate) scripts = ids.ToArray(id => s_scripts[id]);
                    return true;
                }
                finally
                {
                    s_lock.ExitReadLock();
                }
            }
        }
    }
}
