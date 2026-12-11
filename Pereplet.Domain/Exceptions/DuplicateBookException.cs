namespace Pereplet.Domain.Exceptions;

public sealed class DuplicateBookException()
    : Exception("Книга с таким названием у этого автора уже есть в библиотеке.");
