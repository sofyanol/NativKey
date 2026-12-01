namespace QuickTranslateAI;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, "QuickTranslateAI_SingleInstance_Mutex", out var isNewInstance);
        if (!isNewInstance)
        {
            return;
        }

        // Unlock 1ms multimedia timer resolution for true 120fps animations.
        NativeMethods.timeBeginPeriod(1);
        try
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new TrayAppContext());
        }
        finally
        {
            NativeMethods.timeEndPeriod(1);
        }
    }
}
