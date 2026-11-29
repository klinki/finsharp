using FinSharp.Api;
using System;
using System.Runtime.Serialization;

namespace FinSharp.PragueStockExchange
{
    [Serializable]
    public class DataNotFoundException : PragueStockExchangeException
    {
        public DataNotFoundException()
        {
        }

        public DataNotFoundException(string message) : base(message)
        {
        }

        public DataNotFoundException(string message, Exception innerException) : base(message, innerException)
        {
        }

#if !NET8_0_OR_GREATER
        protected DataNotFoundException(SerializationInfo info, StreamingContext context) : base(info, context)
        {
        }
#endif
    }

    [Serializable]
    public class PragueStockExchangeException : InvestmentApiException
    {
        public PragueStockExchangeException()
        {
        }

        public PragueStockExchangeException(string message) : base(message)
        {
        }

        public PragueStockExchangeException(string message, Exception innerException) : base(message, innerException)
        {
        }

#if !NET8_0_OR_GREATER
        protected PragueStockExchangeException(SerializationInfo info, StreamingContext context) : base(info, context)
        {
        }
#endif
    }
}
