namespace BloodBankConnect.Web.Services.Exceptions;

public class EntityNotFoundException : Exception
{
    public EntityNotFoundException(string entityName, object key)
        : base($"{entityName} with identifier '{key}' was not found.") { }
}

public class InsufficientStockException : Exception
{
    public InsufficientStockException(string message) : base(message) { }
}

public class DonorIneligibleException : Exception
{
    public DonorIneligibleException(string message) : base(message) { }
}

public class DuplicateEntityException : Exception
{
    public DuplicateEntityException(string message) : base(message) { }
}
