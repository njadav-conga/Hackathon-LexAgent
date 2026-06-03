using LexAgent.Api.Contracts;

namespace LexAgent.Api.Services;

public interface IResearchResponseBuilder
{
    ResearchResponse Build(ResearchRequest request);
}