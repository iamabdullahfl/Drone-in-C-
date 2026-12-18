using System;
using System.Windows.Forms;

namespace Drone;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new DroneForm());
    }
}
