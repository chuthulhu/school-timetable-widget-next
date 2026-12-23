using SchoolTimetableWidget.Desktop.Features.DisplaySettings;
using System.Globalization;
using SchoolTimetableWidget.Core.Features.Semesters;
using System.Text.Json;
using System.Text.Json.Serialization;
using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.Persistence;

namespace SchoolTimetableWidget.Desktop.Infrastructure.Persistence;

/// <summary>Versioned storage DTOs. Domain values have no serialization attributes.</summary>
public static class ProfileJson
{
    internal const int CurrentVersion = 6;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false
    };

    public static byte[] Serialize(ProfileSnapshot value)
    {
        var document = new DocumentV6(CurrentVersion, new ProfileV6(value.SemesterSets.Select(SemesterV6.From).ToArray(),
            value.ActiveSemesterId.ToString("D"), new Presentation(value.ShowLunch), DisplayV3.From(value.Display),
            value.DisplayPresets.Items.Select(UserPreset.From).ToArray()));
        var bytes = JsonSerializer.SerializeToUtf8Bytes(document, Options);
        // Validate the complete storage document before any file I/O.
        _ = Deserialize(bytes);
        return bytes;
    }

    public static ProfileSnapshot Deserialize(ReadOnlySpan<byte> bytes)
    {
        using var json = JsonDocument.Parse(bytes.ToArray(), new JsonDocumentOptions { AllowDuplicateProperties = false });
        if (!json.RootElement.TryGetProperty("schemaVersion", out var version) || !version.TryGetInt32(out var number))
            throw new JsonException("Missing schema version.");
        if (number is < 1 or > CurrentVersion) throw new UnsupportedProfileVersionException();
        ValidateTableShapes(json.RootElement);
        if (number is 5 or CurrentVersion)
        {
            var p = number == 5
                ? Upgrade(JsonSerializer.Deserialize<DocumentV5>(bytes, Options) ?? throw new JsonException("Null document."))
                : JsonSerializer.Deserialize<DocumentV6>(bytes, Options)?.Profile ?? throw new JsonException("Null document.");
            return new(p.SemesterSets.Select(e => e is null ? throw new JsonException("Null semester.") : e.ToDomain(number == 5)),
                ParseId(p.ActiveSemesterId), p.Presentation.ShowLunchBetweenPeriods4And5, p.Display.ToValue(),
                new UserDisplayPresetLibrary(p.DisplayPresets.Select(e => e is null ? throw new JsonException("Null preset.") : e.ToValue())));
        }
        var document = number switch
        {
            1 => Upgrade(JsonSerializer.Deserialize<DocumentV1>(bytes, Options) ?? throw new JsonException("Null document.")),
            2 => Upgrade(JsonSerializer.Deserialize<DocumentV2>(bytes, Options) ?? throw new JsonException("Null document.")),
            3 => Upgrade(JsonSerializer.Deserialize<DocumentV3>(bytes, Options) ?? throw new JsonException("Null document.")),
            _ => JsonSerializer.Deserialize<Document>(bytes, Options) ?? throw new JsonException("Null document.")
        };
        var profile = document.Profile;
        var semester = new SemesterSet(ProfileSnapshot.DefaultSemesterId, "기본 학기", ReadWeek(profile.Timetable, true),
            Period.ToDomain(profile.PeriodSchedule, true), UpgradeOverrides(profile.DateOverrides).Select(e => e.ToDomain(true)));
        return new([semester], semester.SemesterId, profile.Presentation.ShowLunchBetweenPeriods4And5, profile.Display.ToValue(),
            new UserDisplayPresetLibrary(profile.DisplayPresets.Select(p => p is null
                ? throw new JsonException("Null user preset.") : p.ToValue())));
    }

    private static void ValidateTableShapes(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Array)
        { foreach (var item in node.EnumerateArray()) ValidateTableShapes(item); }
        else if (node.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in node.EnumerateObject())
            {
                if (property.Name is "table" or "colors" or "clock" && property.Value.ValueKind != JsonValueKind.Object)
                    throw new JsonException("Invalid table settings.");
                ValidateTableShapes(property.Value);
            }
        }
    }

    private static WeeklyTimetable ReadWeek(Cell[] timetable, bool legacy = false)
    {
        if (legacy && timetable.Length != 35)
            throw new JsonException("Legacy timetable requires 35 cells.");
        return new(timetable.Select(c => c is null ? throw new JsonException("Null cell.") : c.ToDomain()));
    }

    private static Cell[] WriteWeek(WeeklyTimetable timetable, int visibleCount) => timetable.Cells
        .Take(Math.Max(visibleCount, timetable.LastFilledPeriod) * WeeklyTimetable.DayCount)
        .Select(Cell.From).ToArray();

    private sealed record DocumentV6(int SchemaVersion, ProfileV6 Profile);
    private sealed record ProfileV6(SemesterV6[] SemesterSets, string ActiveSemesterId,
        Presentation Presentation, DisplayV3 Display, UserPreset[] DisplayPresets);
    private sealed record SemesterV6(string SemesterId, string DisplayName, Cell[] Timetable, Period[] PeriodSchedule,
        OverrideV6[] DateOverrides, VacationDto[] Vacations)
    {
        public static SemesterV6 From(SemesterSet value) => new(value.SemesterId.ToString("D"), value.DisplayName,
            WriteWeek(value.Timetable, value.Schedule.PeriodCount), Period.From(value.Schedule),
            value.Overrides.Select(e => OverrideV6.From(e, value.Schedule.PeriodCount)).ToArray(),
            value.Vacations.Select(v => VacationDto.From(v, value.Schedule.PeriodCount)).ToArray());
        public SemesterSet ToDomain(bool legacy) => new(ParseId(SemesterId), DisplayName,
            ReadWeek(Timetable, legacy), Period.ToDomain(PeriodSchedule, legacy),
            DateOverrides.Select(e => e is null ? throw new JsonException("Null override.") : e.ToDomain(legacy)),
            Vacations.Select(v => v is null ? throw new JsonException("Null vacation.") : v.ToDomain()));
    }
    private sealed record VacationDto(string VacationId, string Name, DateOnly StartDate, DateOnly EndDate, Period[]? PeriodSchedule,
        Cell[]? Timetable, LessonDto[] Lessons)
    {
        public static VacationDto From(VacationPeriod value, int visibleCount) => new(value.VacationId.ToString("D"), value.Name,
            value.Start, value.End, value.Schedule is null ? null : Period.From(value.Schedule),
            value.Supplementary is null ? null : WriteWeek(value.Supplementary, visibleCount),
            value.Lessons.Select(LessonDto.From).ToArray());
        public VacationPeriod ToDomain() => new(ParseId(VacationId), Name, StartDate, EndDate,
            Timetable is null ? null : ReadWeek(Timetable),
            Lessons.Select(row => row is null ? throw new JsonException("Null lesson.") : row.ToDomain()),
            PeriodSchedule is null ? null : Period.ToDomain(PeriodSchedule));
    }
    private sealed record LessonDto(DateOnly Date, int PeriodNumber, string SubjectText, string ClassText)
    {
        public static LessonDto From(VacationLesson lesson) =>
            new(lesson.Date, lesson.PeriodNumber, lesson.Value.SubjectText, lesson.Value.ClassText);
        public VacationLesson ToDomain() => new(Date, PeriodNumber, new(SubjectText, ClassText));
    }
    private sealed record OverrideV6(string Date, Cell[]? Timetable, Period[]? PeriodSchedule, string? TimetableSourceDay)
    {
        public static OverrideV6 From(DateSpecificOverride value, int visibleCount) => new(value.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            value.Timetable?.Values.Take(Math.Max(visibleCount, value.Timetable.LastFilledPeriod))
                .Select((v, i) => new Cell(value.Day.ToString(), i + 1, v.SubjectText, v.ClassText)).ToArray(),
            value.Schedule is null ? null : Period.From(value.Schedule), value.TimetableSourceDay?.ToString());
        public DateSpecificOverride ToDomain(bool legacy)
        {
            var date = DateOnly.ParseExact(Date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            DayTimetable? day = null;
            if (Timetable is { } cells)
            {
                if (legacy && cells.Length != 7) throw new JsonException("Legacy date timetable requires 7 cells.");
                var expectedDay = (SchoolDay)((int)date.DayOfWeek - 1);
                var domain = cells.Select(c => c is null ? throw new JsonException("Null cell.") : c.ToDomain()).ToArray();
                if (domain.Where((c, i) => c.Day != expectedDay || c.PeriodNumber != i + 1).Any())
                    throw new JsonException("Date timetable identity mismatch.");
                day = new(domain.Select(c => c.Value));
            }
            return new(date, day, PeriodSchedule is null ? null : Period.ToDomain(PeriodSchedule, legacy),
                TimetableSourceDay is null ? null : ParseName<SchoolDay>(TimetableSourceDay));
        }
    }

    private sealed record DocumentV5(int SchemaVersion, ProfileV5 Profile);
    private sealed record ProfileV5(SemesterV5[] SemesterSets, string ActiveSemesterId,
        Presentation Presentation, DisplayV3 Display, UserPreset[] DisplayPresets);
    private sealed record SemesterV5(string SemesterId, string DisplayName, Cell[] Timetable, Period[] PeriodSchedule, Override[] DateOverrides);
    private static OverrideV6[] UpgradeOverrides(Override[] entries) => entries.Select(e => e is null
        ? throw new JsonException("Null override.") : new OverrideV6(e.Date, e.Timetable, e.PeriodSchedule, null)).ToArray();
    private static ProfileV6 Upgrade(DocumentV5 old)
    {
        var p = old.Profile;
        return new(p.SemesterSets.Select(s => s is null ? throw new JsonException("Null semester.") :
            new SemesterV6(s.SemesterId, s.DisplayName, s.Timetable, s.PeriodSchedule, UpgradeOverrides(s.DateOverrides), [])).ToArray(),
            p.ActiveSemesterId, p.Presentation, p.Display, p.DisplayPresets);
    }

    private sealed record Document(int SchemaVersion, Profile Profile);
    private sealed record Profile(Cell[] Timetable, Period[] PeriodSchedule, Override[] DateOverrides,
        Presentation Presentation, DisplayV3 Display, UserPreset[] DisplayPresets);
    private sealed record DocumentV2(int SchemaVersion, ProfileV2 Profile);
    private sealed record ProfileV2(Cell[] Timetable, Period[] PeriodSchedule, Override[] DateOverrides, Presentation Presentation, Display Display);
    private sealed record DocumentV1(int SchemaVersion, ProfileV1 Profile);
    private sealed record ProfileV1(Cell[] Timetable, Period[] PeriodSchedule, Override[] DateOverrides, Presentation Presentation);
    private static Document Upgrade(DocumentV1 old) => new(4, new(old.Profile.Timetable, old.Profile.PeriodSchedule,
        old.Profile.DateOverrides, old.Profile.Presentation, DisplayV3.From(DisplayPresets.Create(DisplayPreset.Standard)), []));
    private static Document Upgrade(DocumentV2 old) => new(4, new(old.Profile.Timetable, old.Profile.PeriodSchedule,
        old.Profile.DateOverrides, old.Profile.Presentation, DisplayV3.From(old.Profile.Display.ToValue()), []));

    private static T ParseName<T>(string name) where T : struct, Enum =>
        Enum.TryParse<T>(name, out var value) && Enum.IsDefined(value) && value.ToString() == name
            ? value : throw new JsonException("Invalid display value.");

    private sealed record Font(string Source, string Family, string FamilyId);
    private sealed record LegacyFont(string Source, string Family);
    private sealed record LegacyTypography(LegacyFont Font, double Size, string Weight, string Style)
    {
        public ElementTypography ToValue() => Font.Source == "System"
            ? new(new(FontSourceKind.System, Font.Family), Size, ParseName<DisplayFontWeight>(Weight), ParseName<DisplayFontStyle>(Style))
            : throw new JsonException("Unsupported legacy font source.");
    }
    private sealed record Typography(Font Font, double Size, string Weight, string Style)
    {
        public static Typography From(ElementTypography value) => new(new(value.Font.Source.ToString(), value.Font.Family, value.Font.FamilyId),
            value.Size, value.Weight.ToString(), value.Style.ToString());
        public ElementTypography ToValue() => new(new(ParseName<FontSourceKind>(Font.Source), Font.Family, Font.FamilyId),
            Size, ParseName<DisplayFontWeight>(Weight), ParseName<DisplayFontStyle>(Style));
    }
    private sealed record Display(string Preset, string Layout, LegacyTypography Time, LegacyTypography Date, LegacyTypography Weekday,
        LegacyTypography Status, bool Use24Hour, bool ShowSeconds, bool ShowDate, bool ShowWeekday, bool ShowStatus)
    {
        public DisplayConfiguration ToValue()
        {
            var value = new DisplayConfiguration(ParseName<DisplayPreset>(Preset), ParseName<DisplayLayout>(Layout),
                Time.ToValue(), Date.ToValue(), Weekday.ToValue(), Status.ToValue(),
                Use24Hour, ShowSeconds, ShowDate, ShowWeekday, ShowStatus);
            value.Validate();
            return value;
        }
    }
    private sealed record PresetReference(string Kind, string? BuiltIn, string? UserId)
    {
        public static PresetReference From(DisplayPresetReference value) => value.BuiltIn is { } builtIn
            ? new("BuiltIn", builtIn.ToString(), null) : new("User", null, value.UserId!.Value.ToString("D"));
        public DisplayPresetReference ToValue() => (Kind, BuiltIn, UserId) switch
        {
            ("BuiltIn", { } name, null) => DisplayPresetReference.BuiltInPreset(ParseName<DisplayPreset>(name)),
            ("User", null, { } id) => DisplayPresetReference.User(ParseId(id)),
            _ => throw new JsonException("Invalid preset reference.")
        };
    }
    private static Guid ParseId(string id) => Guid.TryParseExact(id, "D", out var value) && value != Guid.Empty
        ? value : throw new JsonException("Invalid preset ID.");
    private sealed record DocumentV3(int SchemaVersion, ProfileV3 Profile);
    private sealed record ProfileV3(Cell[] Timetable, Period[] PeriodSchedule, Override[] DateOverrides,
        Presentation Presentation, LegacyDisplay Display, LegacyUserPreset[] DisplayPresets);
    private static Document Upgrade(DocumentV3 old) => new(4, new(old.Profile.Timetable, old.Profile.PeriodSchedule,
        old.Profile.DateOverrides, old.Profile.Presentation, DisplayV3.From(old.Profile.Display.ToValue()),
        old.Profile.DisplayPresets.Select(p => p is null ? throw new JsonException("Null user preset.") : UserPreset.From(p.ToValue())).ToArray()));
    private sealed record LegacyDisplay(PresetReference Preset, LegacyPayload Settings)
    {
        public DisplayConfiguration ToValue() => Settings.ToValue(Preset.ToValue());
    }
    private sealed record LegacyUserPreset(string Id, string Name, LegacyPayload Settings)
    {
        public UserDisplayPreset ToValue()
        {
            var id = ParseId(Id);
            return new(id, Name, Settings.ToValue(DisplayPresetReference.User(id)));
        }
    }
    private sealed record LegacyPayload(string Layout, LegacyTypography Time, LegacyTypography Date, LegacyTypography Weekday,
        LegacyTypography Status, bool Use24Hour, bool ShowSeconds, bool ShowDate, bool ShowWeekday, bool ShowStatus)
    {
        public DisplayConfiguration ToValue(DisplayPresetReference reference)
        {
            var value = new DisplayConfiguration(reference, ParseName<DisplayLayout>(Layout),
                Time.ToValue(), Date.ToValue(), Weekday.ToValue(), Status.ToValue(),
                Use24Hour, ShowSeconds, ShowDate, ShowWeekday, ShowStatus);
            value.Validate();
            return value;
        }
    }
    private sealed record DisplayV3(PresetReference Preset, DisplayPayload Settings)
    {
        public static DisplayV3 From(DisplayConfiguration value) => new(PresetReference.From(value.Preset), DisplayPayload.From(value));
        public DisplayConfiguration ToValue() => Settings.ToValue(Preset.ToValue());
    }
    private sealed record UserPreset(string Id, string Name, DisplayPayload Settings)
    {
        public static UserPreset From(UserDisplayPreset value) => new(value.Id.ToString("D"), value.Name, DisplayPayload.From(value.Display));
        public UserDisplayPreset ToValue()
        {
            var id = ParseId(Id);
            return new(id, Name, Settings.ToValue(DisplayPresetReference.User(id)));
        }
    }
    private sealed record TableDto(int Version, Typography Header, Typography Cell,
        double HeaderOpacity, double CellOpacity, double CurrentOpacity, double BorderOpacity)
    {
        public static TableDto From(TableAppearance value) => new(1, Typography.From(value.Header), Typography.From(value.Cell),
            value.HeaderOpacity, value.CellOpacity, value.CurrentOpacity, value.BorderOpacity);
        public TableAppearance ToValue()
        {
            if (Version != 1) throw new JsonException("Unsupported table appearance version.");
            var value = new TableAppearance(Header.ToValue(), Cell.ToValue(), HeaderOpacity, CellOpacity, CurrentOpacity, BorderOpacity);
            value.Validate();
            return value;
        }
    }
    private sealed record ColorsDto(int Version, string HeaderBackground, string TodayHeaderBackground, string CellBackground,
        string CurrentBackground, string Border, string HeaderText, string CellText, string ClockText)
    {
        public static ColorsDto From(DisplayColors value) => new(1, value.HeaderBackground.ToString(),
            value.TodayHeaderBackground.ToString(), value.CellBackground.ToString(), value.CurrentBackground.ToString(),
            value.Border.ToString(), value.HeaderText.ToString(), value.CellText.ToString(), value.ClockText.ToString());
        public DisplayColors ToValue()
        {
            if (Version != 1) throw new JsonException("Unsupported display colors version.");
            return new(Rgb(HeaderBackground), Rgb(TodayHeaderBackground), Rgb(CellBackground), Rgb(CurrentBackground),
                Rgb(Border), Rgb(HeaderText), Rgb(CellText), Rgb(ClockText));
        }
        private static RgbColor Rgb(string text) =>
            RgbColor.TryParse(text, out var value) ? value : throw new JsonException("Invalid display color.");
    }
    /// <summary>ADR 0037 clock layout: version 1 and exactly four element slots.</summary>
    private sealed record ClockSlotDto(string Element, int Line, string Position);
    private sealed record ClockDto(int Version, ClockSlotDto[] Elements)
    {
        public static ClockDto From(ClockLayout value) => new(1,
            value.Slots.Select(slot => new ClockSlotDto(slot.Element.ToString(), slot.Line, slot.Position.ToString())).ToArray());
        public ClockLayout ToValue()
        {
            if (Version != 1) throw new JsonException("Unsupported clock layout version.");
            if (Elements is null || Elements.Any(slot => slot is null)) throw new JsonException("Invalid clock layout.");
            var value = new ClockLayout(Elements.Select(slot =>
                new ClockSlot(ParseName<ClockElement>(slot.Element), slot.Line, ParseName<ClockPosition>(slot.Position))));
            try { value.Validate(); }
            catch (ArgumentException error) { throw new JsonException("Invalid clock layout.", error); }
            return value;
        }
    }
    private sealed record DisplayPayload(string Layout, Typography Time, Typography Date, Typography Weekday,
        Typography Status, bool Use24Hour, bool ShowSeconds, bool ShowDate, bool ShowWeekday, bool ShowStatus,
        TableDto? Table = null, ColorsDto? Colors = null, ClockDto? Clock = null)
    {
        public static DisplayPayload From(DisplayConfiguration value) => new(value.Layout.ToString(),
            Typography.From(value.Time), Typography.From(value.Date), Typography.From(value.Weekday), Typography.From(value.Status),
            value.Use24Hour, value.ShowSeconds, value.ShowDate, value.ShowWeekday, value.ShowStatus, TableDto.From(value.Table),
            ColorsDto.From(value.Colors), ClockDto.From(value.Clock));
        public DisplayConfiguration ToValue(DisplayPresetReference reference)
        {
            var value = new DisplayConfiguration(reference, ParseName<DisplayLayout>(Layout),
                Time.ToValue(), Date.ToValue(), Weekday.ToValue(), Status.ToValue(),
                Use24Hour, ShowSeconds, ShowDate, ShowWeekday, ShowStatus)
            { Table = Table?.ToValue() ?? TableAppearance.Default, Colors = Colors?.ToValue() ?? DisplayColors.Default };
            if (Clock is not null) value = value with { Clock = Clock.ToValue() };
            value.Validate();
            return value;
        }
    }
    private sealed record Presentation(bool ShowLunchBetweenPeriods4And5);
    private sealed record Override(string Date, Cell[]? Timetable, Period[]? PeriodSchedule);
    private sealed record Cell(string SchoolDay, int PeriodNumber, string SubjectText, string ClassText)
    {
        public static Cell From(TimetableCell c) => new(c.Day.ToString(), c.PeriodNumber, c.Value.SubjectText, c.Value.ClassText);
        public TimetableCell ToDomain()
        {
            // Only canonical names; numeric enum strings and locale-dependent names are rejected.
            if (!Enum.TryParse<SchoolDay>(SchoolDay, out var day) || !Enum.IsDefined(day) || day.ToString() != SchoolDay)
                throw new JsonException("Invalid school day.");
            return new(day, PeriodNumber, new(SubjectText, ClassText));
        }
    }
    private sealed record Period(int PeriodNumber, string Start, string End)
    {
        private const string TimeFormat = "HH:mm:ss.fffffff";
        public static Period[] From(PeriodSchedule schedule) => schedule.Periods.Select(p => new Period(p.PeriodNumber,
            p.Start.ToString(TimeFormat, CultureInfo.InvariantCulture), p.End.ToString(TimeFormat, CultureInfo.InvariantCulture))).ToArray();
        public static PeriodSchedule ToDomain(Period[] periods, bool legacy = false)
        {
            if (legacy && periods.Length != 7) throw new JsonException("Legacy schedule requires 7 periods.");
            if (periods.Any(p => p is null)) throw new JsonException("Null period.");
            return new(periods.Select(p => new PeriodDefinition(p.PeriodNumber,
                TimeOnly.ParseExact(p.Start, TimeFormat, CultureInfo.InvariantCulture), TimeOnly.ParseExact(p.End, TimeFormat, CultureInfo.InvariantCulture))));
        }
    }
}

public sealed class UnsupportedProfileVersionException : Exception;
