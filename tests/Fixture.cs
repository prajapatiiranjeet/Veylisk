class Fixture
{
    static int Main(string[] args)
    {
        return args.Length == 1 && args[0] == "--uninstall" ? 42 : 1;
    }
}
