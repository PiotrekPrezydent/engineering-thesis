using System.Reflection;

namespace Dara.Clients.Cli.Common.Exceptions;

public class RequestParameterParseException(ParameterInfo parameter, object providedArg) : Exception
{
    
}