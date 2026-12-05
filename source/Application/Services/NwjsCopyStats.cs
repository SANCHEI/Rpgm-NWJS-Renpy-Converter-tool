using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace RpgmvpConverterWinForms
{
    internal sealed class NwjsCopyStats
    {
        /// <summary>
        /// Creates NWJS copy statistics.
        /// </summary>
        /// <param name="extracted">Number of files extracted.</param>
        /// <param name="bytes">Total bytes.</param>
        /// <param name="renamed">Number of files renamed.</param>
        /// <param name="skipped">Number of files skipped.</param>
        public NwjsCopyStats(int extracted, long bytes, int renamed, int skipped)
        {
            Extracted = extracted;
            Bytes = bytes;
            Renamed = renamed;
            Skipped = skipped;
        }

        /// <summary>Number of files extracted.</summary>
        public int Extracted { get; private set; }
        /// <summary>Total bytes.</summary>
        public long Bytes { get; private set; }
        /// <summary>Number of files renamed.</summary>
        public int Renamed { get; private set; }
        /// <summary>Number of files skipped.</summary>
        public int Skipped { get; private set; }
    }
}
