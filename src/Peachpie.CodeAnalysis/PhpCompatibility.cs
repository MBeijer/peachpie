namespace Pchp
{
    // Shared by the compiler and library. A project can restrict its source
    // syntax with LangVersion without changing the runtime seen by other modules.
    internal static class PhpCompatibility
    {
        public const int Major = 8;
        public const int Minor = 4;
        public const int Release = 0;
    }
}
