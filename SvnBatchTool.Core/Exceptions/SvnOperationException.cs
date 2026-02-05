using System;

namespace SvnBatchTool.Core.Exceptions
{
    public class SvnOperationException : Exception
    {
        public SvnOperationException(string message) : base(message)
        {
        }

        public SvnOperationException(string message, Exception innerException) 
            : base(message, innerException)
        {
        }
    }
}