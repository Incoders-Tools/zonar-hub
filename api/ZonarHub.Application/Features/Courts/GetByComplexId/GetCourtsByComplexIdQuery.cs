using ZonarHub.Application.Features.Courts.GetAll;
using MediatR;
using ZonarHub.Domain.Common;

namespace ZonarHub.Application.Features.Courts.GetByComplexId;

public sealed record GetCourtsByComplexIdQuery(Guid ComplexId) : IRequest<Result<IReadOnlyList<CourtDto>>>;
