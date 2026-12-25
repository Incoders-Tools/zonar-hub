using ZonarHub.Domain.Registrations;

namespace ZonarHub.Domain.Scheduling;

/// <summary>
/// Deterministic match scheduler (S3 of <c>match-scheduling.md</c>). Pure: the same request always gives the same
/// schedule.
/// </summary>
/// <remarks>
/// <para>Matches are placed one at a time in request (playing) order. Fixed entries are kept as they are and block
/// their court and their participants first. A match is placed only after every match feeding it ends; when a feeder
/// has no entry the match is left unplaced with <see cref="UnplacedReason.WaitingForPreviousRound"/>.</para>
/// <para>A start is feasible when the whole match (start plus the duration) fits one court slot, the court is free,
/// no known participant plays another match at an overlapping time and every known participant is available: inside
/// one of its <see cref="AvailabilityKind.Available"/> windows, or overlapping none of its
/// <see cref="AvailabilityKind.Unavailable"/> windows (no availability, or available without windows, never
/// restricts). The earliest feasible start wins; between equal starts, the slot listed first.</para>
/// <para>Rest is a soft preference: when a later feasible start of the same day leaves every known participant one
/// duration apart from its other matches, the earliest such start is taken instead; otherwise the earliest start is
/// kept. It never moves a match to another day and never costs a placement: when resting leaves more matches unplaced
/// than scheduling without rest, the preference is dropped for the first rested match and the schedule is rebuilt,
/// until no match is lost (a zone of three on a tight slot plays back to back).</para>
/// <para>A match that cannot be placed reports <see cref="UnplacedReason.ParticipantUnavailable"/> when some free court
/// time would fit it but for availability, else <see cref="UnplacedReason.NoSlot"/>.</para>
/// </remarks>
public static class MatchScheduler
{
    private const int MinutesPerDay = 24 * 60;

    /// <summary>Places the request's matches; see the type remarks for the rules.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The duration is outside <see cref="MatchDuration"/>.</exception>
    public static ScheduleResult Schedule(ScheduleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!MatchDuration.IsValid(request.DurationMinutes))
            throw new ArgumentOutOfRangeException(nameof(request), request.DurationMinutes, "The match duration is out of range.");

        var slots = request.Slots
            .Select((slot, index) => (Slot: slot, Index: index))
            .OrderBy(item => item.Slot.Date)
            .ThenBy(item => item.Slot.Start)
            .ThenBy(item => item.Index)
            .Select(item => item.Slot)
            .ToList();

        var withoutRest = Run(request, slots, rest: false, unrested: new HashSet<string>());
        var unrested = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            var rested = Run(request, slots, rest: true, unrested);
            if (rested.Result.Unplaced.Count <= withoutRest.Result.Unplaced.Count)
                return rested.Result;

            var next = rested.RestedMatchIds.FirstOrDefault(matchId => !unrested.Contains(matchId));
            if (next is null)
                return withoutRest.Result;

            unrested.Add(next);
        }
    }

    /// <summary>
    /// One greedy pass in playing order. With <paramref name="rest"/>, matches outside <paramref name="unrested"/> take
    /// the earliest rested start of the day; <c>RestedMatchIds</c> lists, in order, those placed later than their
    /// earliest feasible start because of it.
    /// </summary>
    private static (ScheduleResult Result, List<string> RestedMatchIds) Run(
        ScheduleRequest request,
        IReadOnlyList<CourtSlot> slots,
        bool rest,
        IReadOnlySet<string> unrested)
    {
        var board = new Board(request);
        var duration = request.DurationMinutes;
        var unplaced = new List<UnplacedMatch>();
        var restedMatchIds = new List<string>();

        foreach (var match in request.Matches)
        {
            if (board.IsPlaced(match.MatchId))
                continue;

            if (!board.TryReadyAt(match, out var ready))
            {
                unplaced.Add(new UnplacedMatch(match.MatchId, UnplacedReason.WaitingForPreviousRound));
                continue;
            }

            var blockedByAvailability = false;
            var feasible = new List<(long Start, CourtSlot Slot)>();
            foreach (var slot in slots)
            {
                foreach (var start in board.Candidates(match, slot, ready, duration))
                {
                    var end = start + duration;
                    if (!board.CourtFree(slot.CourtId, start, end, except: null) || board.ParticipantBusy(match, start, end, except: null))
                        continue;

                    if (!board.Available(match, slot.Date, start, end))
                    {
                        blockedByAvailability = true;
                        continue;
                    }

                    feasible.Add((start, slot));
                }
            }

            if (feasible.Count == 0)
            {
                unplaced.Add(new UnplacedMatch(
                    match.MatchId,
                    blockedByAvailability ? UnplacedReason.ParticipantUnavailable : UnplacedReason.NoSlot));
                continue;
            }

            // Candidates of one slot ascend; the stable sort keeps the slot order between equal starts.
            var ordered = feasible.OrderBy(candidate => candidate.Start).ToList();
            var earliest = ordered[0];
            var chosen = earliest;
            if (rest && !unrested.Contains(match.MatchId))
            {
                var rested = ordered.FirstOrDefault(candidate =>
                    candidate.Slot.Date == earliest.Slot.Date && board.Rested(match, candidate.Start, candidate.Start + duration, duration));
                if (rested.Slot is not null)
                {
                    chosen = rested;
                    if (rested.Start != earliest.Start)
                        restedMatchIds.Add(match.MatchId);
                }
            }

            board.Place(match, new ScheduledMatch(
                match.MatchId,
                chosen.Slot.CourtId,
                chosen.Slot.Date,
                TimeOf(chosen.Start),
                TimeOf(chosen.Start + duration)));
        }

        return (new ScheduleResult(board.OrderedEntries(), unplaced), restedMatchIds);
    }

    /// <summary>
    /// Warnings of a manually placed <paramref name="entry"/> against <see cref="ScheduleRequest.Fixed"/> (the other
    /// stored entries; one of the same match is ignored), in <see cref="ScheduleWarning"/> order. An entry of a match not
    /// in <see cref="ScheduleRequest.Matches"/> has no participants and no feeders.
    /// </summary>
    public static IReadOnlyList<ScheduleWarning> Check(ScheduleRequest request, ScheduledMatch entry)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(entry);

        var others = request with { Fixed = (request.Fixed ?? []).Where(other => other.MatchId != entry.MatchId).ToList() };
        var board = new Board(others);
        var match = request.Matches.FirstOrDefault(candidate => candidate.MatchId == entry.MatchId)
            ?? new SchedulableMatch(entry.MatchId, [], []);
        var start = Absolute(entry.Date, entry.Start);
        var end = Absolute(entry.Date, entry.End);
        var warnings = new List<ScheduleWarning>();

        if (!board.CourtFree(entry.CourtId, start, end, except: entry.MatchId))
            warnings.Add(ScheduleWarning.CourtBusy);

        if (!request.Slots.Any(slot =>
                slot.CourtId == entry.CourtId && slot.Date == entry.Date && slot.Start <= entry.Start && entry.End <= slot.End))
            warnings.Add(ScheduleWarning.OutsideSlot);

        if (!board.Available(match, entry.Date, start, end))
            warnings.Add(ScheduleWarning.ParticipantUnavailable);

        if (board.ParticipantBusy(match, start, end, except: entry.MatchId))
            warnings.Add(ScheduleWarning.ParticipantBusy);

        if (match.FeederMatchIds.Any(feeder => board.EndOf(feeder) is { } feederEnd && feederEnd > start))
            warnings.Add(ScheduleWarning.BeforePreviousRound);

        return warnings;
    }

    /// <summary>Minutes since <see cref="DateOnly.MinValue"/>, so times of different days compare directly.</summary>
    private static long Absolute(DateOnly date, TimeOnly time) =>
        (long)date.DayNumber * MinutesPerDay + time.Hour * 60 + time.Minute;

    private static long DayStart(DateOnly date) => (long)date.DayNumber * MinutesPerDay;

    private static TimeOnly TimeOf(long absolute) => TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(absolute % MinutesPerDay));

    /// <summary>The entries placed so far, with the court and participant occupation they cause.</summary>
    private sealed class Board
    {
        private readonly Dictionary<string, SchedulableMatch> _matches;
        private readonly Dictionary<string, int> _order;
        private readonly Dictionary<string, ScheduledMatch> _entries = new(StringComparer.Ordinal);
        private readonly Dictionary<Guid, List<(long Start, long End, string MatchId)>> _courts = [];
        private readonly Dictionary<string, List<(long Start, long End, string MatchId)>> _participants = new(StringComparer.Ordinal);
        private readonly IReadOnlyDictionary<string, RegistrationAvailability> _availability;

        public Board(ScheduleRequest request)
        {
            _matches = new Dictionary<string, SchedulableMatch>(StringComparer.Ordinal);
            _order = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var match in request.Matches)
            {
                _order.TryAdd(match.MatchId, _order.Count);
                _matches.TryAdd(match.MatchId, match);
            }

            _availability = request.Availability ?? new Dictionary<string, RegistrationAvailability>();
            foreach (var entry in request.Fixed ?? [])
            {
                if (!_entries.ContainsKey(entry.MatchId))
                    Place(_matches.GetValueOrDefault(entry.MatchId) ?? new SchedulableMatch(entry.MatchId, [], []), entry);
            }
        }

        public bool IsPlaced(string matchId) => _entries.ContainsKey(matchId);

        public long? EndOf(string matchId) =>
            _entries.TryGetValue(matchId, out var entry) ? Absolute(entry.Date, entry.End) : null;

        /// <summary>The time every feeder has ended by; false while a feeder has no entry.</summary>
        public bool TryReadyAt(SchedulableMatch match, out long ready)
        {
            ready = long.MinValue;
            foreach (var feeder in match.FeederMatchIds)
            {
                if (EndOf(feeder) is not { } end)
                    return false;

                ready = Math.Max(ready, end);
            }

            return true;
        }

        /// <summary>
        /// Every start in <paramref name="slot"/> where the earliest feasible (or rested) start can lie: the slot start,
        /// the ready time and each end of an occupation, availability window or rest gap; one of them is always the
        /// earliest start that satisfies every rule. Ascending.
        /// </summary>
        public IEnumerable<long> Candidates(SchedulableMatch match, CourtSlot slot, long ready, int duration)
        {
            var first = Math.Max(Absolute(slot.Date, slot.Start), ready);
            var last = Absolute(slot.Date, slot.End) - duration;
            if (first > last)
                return [];

            var points = new SortedSet<long> { first };
            foreach (var busy in _courts.GetValueOrDefault(slot.CourtId) ?? [])
                points.Add(busy.End);

            foreach (var participant in match.ParticipantIds)
            {
                foreach (var busy in _participants.GetValueOrDefault(participant) ?? [])
                {
                    points.Add(busy.End);
                    points.Add(busy.End + duration);
                }

                if (_availability.GetValueOrDefault(participant) is { } availability)
                {
                    foreach (var window in availability.Windows.Where(window => window.Date == slot.Date))
                    {
                        points.Add(Absolute(window.Date, window.Start));
                        points.Add(Absolute(window.Date, window.End));
                    }
                }
            }

            return points.GetViewBetween(first, last);
        }

        public bool CourtFree(Guid courtId, long start, long end, string? except) =>
            !(_courts.GetValueOrDefault(courtId) ?? []).Any(busy => busy.MatchId != except && busy.Start < end && start < busy.End);

        public bool ParticipantBusy(SchedulableMatch match, long start, long end, string? except) =>
            match.ParticipantIds.Any(participant => (_participants.GetValueOrDefault(participant) ?? [])
                .Any(busy => busy.MatchId != except && busy.Start < end && start < busy.End));

        /// <summary>Whether every known participant has no other match within one duration of this one.</summary>
        public bool Rested(SchedulableMatch match, long start, long end, int gap) =>
            match.ParticipantIds.All(participant => !(_participants.GetValueOrDefault(participant) ?? [])
                .Any(busy => busy.Start < end + gap && start - gap < busy.End));

        public bool Available(SchedulableMatch match, DateOnly date, long start, long end) =>
            match.ParticipantIds.All(participant =>
                _availability.GetValueOrDefault(participant) is not { } availability || IsAvailable(availability, date, start, end));

        public void Place(SchedulableMatch match, ScheduledMatch entry)
        {
            _entries[entry.MatchId] = entry;
            var interval = (Absolute(entry.Date, entry.Start), Absolute(entry.Date, entry.End), entry.MatchId);
            Occupy(_courts, entry.CourtId, interval);
            foreach (var participant in match.ParticipantIds)
                Occupy(_participants, participant, interval);
        }

        /// <summary>By date, start, then match order (entries of unknown matches last, by id).</summary>
        public IReadOnlyList<ScheduledMatch> OrderedEntries() =>
            _entries.Values
                .OrderBy(entry => entry.Date)
                .ThenBy(entry => entry.Start)
                .ThenBy(entry => _order.GetValueOrDefault(entry.MatchId, int.MaxValue))
                .ThenBy(entry => entry.MatchId, StringComparer.Ordinal)
                .ToList();

        private static bool IsAvailable(RegistrationAvailability availability, DateOnly date, long start, long end)
        {
            if (availability.Windows.Count == 0)
                return true;

            var day = DayStart(date);
            var windows = availability.Windows
                .Where(window => window.Date == date)
                .Select(window => (Start: day + window.Start.Hour * 60 + window.Start.Minute, End: day + window.End.Hour * 60 + window.End.Minute));

            return availability.Kind == AvailabilityKind.Available
                ? windows.Any(window => window.Start <= start && end <= window.End)
                : !windows.Any(window => window.Start < end && start < window.End);
        }

        private static void Occupy<TKey>(Dictionary<TKey, List<(long, long, string)>> map, TKey key, (long, long, string) interval)
            where TKey : notnull
        {
            if (!map.TryGetValue(key, out var list))
            {
                list = [];
                map[key] = list;
            }

            list.Add(interval);
        }
    }
}
