using System;
using System.Runtime.Serialization;

namespace FinSharp.Api
{
    /// <summary>
    /// Base class of exceptions thrown from an InvestmentApi
    /// </summary>
    [Serializable]
    public class InvestmentApiException : Exception
    {
        public InvestmentApiException()
        {
        }

        public InvestmentApiException(string message) : base(message)
        {
        }

        public InvestmentApiException(string message, Exception innerException) : base(message, innerException)
        {
        }

#if !NET8_0_OR_GREATER
        protected InvestmentApiException(SerializationInfo info, StreamingContext context) : base(info, context)
        {
        }
#endif
    }
}
