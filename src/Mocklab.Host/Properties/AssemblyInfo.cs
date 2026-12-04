using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Mocklab.Host.Extensions;

[assembly: ProvideApplicationPartFactory(typeof(MocklabApplicationPartFactory))]
[assembly: InternalsVisibleTo("Mocklab.Tests")]
