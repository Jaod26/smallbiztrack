namespace SmallBizTrackG4.Models
{
    /// <summary>Base class for all errors that the app raises on purpose
    /// (the message is always safe to show to the cashier).</summary>
    public class SmallBizException : Exception
    {
        public SmallBizException(string message) : base(message) { }
        public SmallBizException(string message, Exception inner) : base(message, inner) { }
    }

    public class ValidationException : SmallBizException
    {
        public ValidationException(string message) : base(message) { }
    }

    public class DuplicateItemException : SmallBizException
    {
        public DuplicateItemException(string kind, string name)
            : base($"{kind} \"{name}\" already exists.") { }
    }

    public class ItemNotFoundException : SmallBizException
    {
        public ItemNotFoundException(string kind, int id)
            : base($"{kind} with ID {id} was not found (it may have been deleted).") { }
    }

    public class InsufficientStockException : SmallBizException
    {
        public string ProductName { get; }
        public int Requested { get; }
        public int Available { get; }

        public InsufficientStockException(string productName, int requested, int available)
            : base($"Not enough stock for \"{productName}\". Requested {requested}, only {available} left.")
        {
            ProductName = productName;
            Requested = requested;
            Available = available;
        }
    }

    public class InvalidPaymentException : SmallBizException
    {
        public InvalidPaymentException(string message) : base(message) { }
    }

    public class CustomerHasBalanceException : SmallBizException
    {
        public CustomerHasBalanceException(string name, decimal balance)
            : base($"{name} still owes {balance:N2}. Collect or clear the utang before deleting this customer.") { }
    }

    public class DataStoreException : SmallBizException
    {
        public DataStoreException(string message, Exception inner) : base(message, inner) { }
    }
}
