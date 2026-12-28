// A fake setup for the tests: it only waits, as an installer does that stays open to offer a button. It ends by itself after a minute.
using System;
using System.Threading;

static class Fake
{
    static int Main(string[] a)
    {
        int ms;
        Thread.Sleep(a.Length > 0 && int.TryParse(a[0], out ms) ? Math.Min(ms, 60000) : 0);
        return 0;
    }
}
