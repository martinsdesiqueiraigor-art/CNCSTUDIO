namespace CncStudio.Core.Cam3D;

/// <summary>CAM-DESEMPENHO-01: divide uma conta entre os núcleos; cada índice escreve só no próprio lugar, e o resultado não depende da ordem.</summary>
internal static class Cores
{
    /// <summary>Em paralelo; na web (um fio só), em ordem. O resultado é o mesmo.</summary>
    public static void Each(int count, Action<int> body, CancellationToken cancel = default)
    {
        if (!OperatingSystem.IsBrowser())
        {
            Parallel.For(0, count, new ParallelOptions { CancellationToken = cancel }, body);
            return;
        }

        for (int i = 0; i < count; i++)
        {
            cancel.ThrowIfCancellationRequested();
            body(i);
        }
    }
}
