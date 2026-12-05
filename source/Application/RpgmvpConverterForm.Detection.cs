using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace RpgmvpConverterWinForms
{
    public sealed partial class RpgmvpConverterForm
    {
        private static GameEngine DetectEngine(string inputPath)
        {
            return EngineDetector.DetectEngine(inputPath);
        }

        private static GameEngine DetectEngineFast(string inputPath)
        {
            return EngineDetector.DetectEngineFast(inputPath);
        }

        private static GameEngine DetectDirectFileEngine(string path)
        {
            return EngineDetector.DetectDirectFileEngine(path);
        }

    }
}
