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
    internal sealed class FileStats
    {
        /// <summary>
        /// Creates file statistics.
        /// </summary>
        /// <param name="count">Number of files.</param>
        /// <param name="bytes">Total bytes.</param>
        public FileStats(int count, long bytes)
        {
            Count = count;
            Bytes = bytes;
        }

        /// <summary>Number of files.</summary>
        public int Count { get; private set; }
        /// <summary>Total bytes.</summary>
        public long Bytes { get; private set; }
    }
}
