using Serilog;
using System;
using System.Collections.Generic;
using System.Text;

namespace Blep.Core;

public class Downloader
{
    private static readonly string _downloadLink = "https://cdn.vintagestory.at/gamefiles/stable/vs_install_win-x64_{0}.exe";
    public static async void StartDownloading(string version)
    {
        var link = string.Format(_downloadLink, version);

        
    }


}
