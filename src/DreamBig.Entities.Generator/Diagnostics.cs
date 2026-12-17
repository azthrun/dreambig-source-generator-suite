using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace DreamBig.Entities.Generator;

/// <summary>
/// Every diagnostic the generator and <see cref="UnseenTypeAnalyzer"/> report. IDs are <c>DBENT</c> plus three digits; each one is listed in
/// <c>AnalyzerReleases.Unshipped.md</c> and documented on its help-link page in the Product's <c>diagnostics/</c> folder.
/// </summary>
internal static class Diagnostics
{
    private const string HelpLinkBase = "https://github.com/azthrun/dreambig-source-generator-suite/blob/main/src/DreamBig.Entities/diagnostics/";

    // DBENT001, DBENT002, DBENT004 to DBENT007, DBENT011 and DBENT017 each have two descriptors that differ only in their
    // message: DBENT001 and DBENT004 one for the Entity and one for a containing type, DBENT002 one for a struct and one for
    // a static class, DBENT005 to DBENT007 and DBENT017 one for the Entity and one for the Entity defaults, DBENT011 one
    // for a Member group and one for Id equality.
    // DBENT009 has three: for a member of another type, for one that cannot be set, and for one whose type is the right one
    // but that only another source generator's global using gives it.
    // DBENT015 has five: for a type no Entity can have, on the Entity and on the Entity defaults, and for one this Entity
    // cannot have, from its own setting, the Entity defaults or a base Entity. Everything else those of one ID share comes
    // from these consts, so they cannot drift apart.
    // (Release tracking needs each descriptor created with constant arguments in place, so a shared factory method
    // would hide the rule from it.)
    private const string NoEffectId = "DBENT011";
    private const string NoEffectTitle = "A setting on a derived Entity has no effect";
    private const string NoEffectCategory = "Usage";
    private const DiagnosticSeverity NoEffectSeverity = DiagnosticSeverity.Warning;
    private const string NoEffectDescription = "An Entity that derives from another Entity inherits all its Member groups, so switching one of them off on the derived Entity does nothing. Whether a hierarchy has Id equality is decided by its topmost Entity alone.";
    private const string NoEffectHelpLink = HelpLinkBase + NoEffectId + ".md";

    private const string PartialId = "DBENT001";
    private const string PartialTitle = "An Entity and its containing types must be partial";
    private const string PartialCategory = "Usage";
    private const DiagnosticSeverity PartialSeverity = DiagnosticSeverity.Error;
    private const string PartialDescription = "DreamBig.Entities adds members to a type marked with [Entity] by generating another part of it, so the type and every type that contains it must be declared partial.";
    private const string PartialHelpLink = HelpLinkBase + PartialId + ".md";

    private const string TargetKindId = "DBENT002";
    private const string TargetKindTitle = "An Entity must be a class or record class that is not static";
    private const string TargetKindCategory = "Usage";
    private const DiagnosticSeverity TargetKindSeverity = DiagnosticSeverity.Error;
    private const string TargetKindDescription = "An Entity is a reference type that has instances, so DreamBig.Entities generates nothing for a struct, record struct or static class marked with [Entity].";
    private const string TargetKindHelpLink = HelpLinkBase + TargetKindId + ".md";

    private const string FileLocalId = "DBENT004";
    private const string FileLocalTitle = "An Entity and its containing types must not be file-local";
    private const string FileLocalCategory = "Usage";
    private const DiagnosticSeverity FileLocalSeverity = DiagnosticSeverity.Error;
    private const string FileLocalDescription = "DreamBig.Entities adds members to a type marked with [Entity] by generating another part of it in another file, so neither the type nor a type that contains it can have the file modifier.";
    private const string FileLocalHelpLink = HelpLinkBase + FileLocalId + ".md";

    private const string TimestampTypeId = "DBENT005";
    private const string TimestampTypeTitle = "TimestampType must be DateTimeOffset or DateTime";
    private const string TimestampTypeCategory = "Usage";
    private const DiagnosticSeverity TimestampTypeSeverity = DiagnosticSeverity.Error;
    private const string TimestampTypeDescription = "The timestamps DreamBig.Entities generates are a System.DateTimeOffset (the default) or a System.DateTime, so it generates nothing for an Entity whose TimestampType, its own or the one from the Entity defaults, is any other type.";
    private const string TimestampTypeHelpLink = HelpLinkBase + TimestampTypeId + ".md";

    private const string NameTemplateId = "DBENT006";
    private const string NameTemplateTitle = "A Name template must give a valid C# identifier";
    private const string NameTemplateCategory = "Usage";
    private const DiagnosticSeverity NameTemplateSeverity = DiagnosticSeverity.Error;
    private const string NameTemplateDescription = "DreamBig.Entities names a generated member after its Name template, in which {Entity} stands for the Entity's name and is the only placeholder, so it generates nothing for an Entity with a template, its own or one from the Entity defaults, that does not give a valid C# identifier.";
    private const string NameTemplateHelpLink = HelpLinkBase + NameTemplateId + ".md";

    private const string InitId = "DBENT007";
    private const string InitTitle = "SetterAccess Init needs C# 9 and IsExternalInit";
    private const string InitCategory = "Usage";
    private const DiagnosticSeverity InitSeverity = DiagnosticSeverity.Error;
    private const string InitDescription = "With SetterAccess Init, DreamBig.Entities generates members with init accessors, which need C# 9 or later and the type System.Runtime.CompilerServices.IsExternalInit, so without them it generates nothing for an Entity whose SetterAccess, its own or the one from the Entity defaults, is Init.";
    private const string InitHelpLink = HelpLinkBase + InitId + ".md";

    private const string UnusableMemberId = "DBENT009";
    private const string UnusableMemberTitle = "A member of the Entity cannot take the place of the generated one";
    private const string UnusableMemberCategory = "Usage";
    private const DiagnosticSeverity UnusableMemberSeverity = DiagnosticSeverity.Error;
    private const string UnusableMemberDescription = "A member the Entity declares or inherits, with the name of one DreamBig.Entities would generate, has to have the generated member's type and be a property or field the Entity can read and set. Otherwise the Entity does not get the interface of that Member group. Neither is needed when the Entity implements the interface's member explicitly itself.";
    private const string UnusableMemberHelpLink = HelpLinkBase + UnusableMemberId + ".md";

    private const string MemberTypeId = "DBENT015";
    private const string MemberTypeTitle = "A generated member cannot have the type from a setting";
    private const string MemberTypeCategory = "Usage";
    private const DiagnosticSeverity MemberTypeSeverity = DiagnosticSeverity.Error;
    private const string MemberTypeDescription = "IdType, ActorType and ConcurrencyTokenType are the types of public properties that DreamBig.Entities generates in a file of its own and exposes through a generic interface, so each has to be a type such a property can have and at least as accessible as the Entity. Otherwise nothing is generated for the Entity.";
    private const string MemberTypeHelpLink = HelpLinkBase + MemberTypeId + ".md";

    /// <summary>What to do about a global using that the generator cannot see. The same alias twice is an error (CS1537).</summary>
    public const string GlobalUsingAdvice = "use the type's full name or write the using in your project (an alias under another name)";

    private const string UnseenTypeId = "DBENT017";
    private const string UnseenTypeTitle = "A setting needs a type or global using that another source generator emits";
    private const string UnseenTypeCategory = "Usage";
    private const DiagnosticSeverity UnseenTypeSeverity = DiagnosticSeverity.Error;
    private const string UnseenTypeDescription = "Source generators cannot see each other's output, so DreamBig.Entities cannot use an IdType, TimestampType, ActorType or ConcurrencyTokenType that needs a type or a global using that another one emits. The generated members get the type they would have without the setting.";
    private const string UnseenTypeHelpLink = HelpLinkBase + UnseenTypeId + ".md";

    public static readonly DiagnosticDescriptor EntityMustBePartial = new(
        id: PartialId,
        title: PartialTitle,
        messageFormat: "The Entity '{0}' must be declared partial so DreamBig.Entities can add its members",
        category: PartialCategory,
        defaultSeverity: PartialSeverity,
        isEnabledByDefault: true,
        description: PartialDescription,
        helpLinkUri: PartialHelpLink);

    /// <summary>DBENT001 for a containing type of a nested Entity, so the message names both types.</summary>
    public static readonly DiagnosticDescriptor ContainingTypeMustBePartial = new(
        id: PartialId,
        title: PartialTitle,
        messageFormat: "Type '{0}' must be declared partial so DreamBig.Entities can add the members of the Entity '{1}'",
        category: PartialCategory,
        defaultSeverity: PartialSeverity,
        isEnabledByDefault: true,
        description: PartialDescription,
        helpLinkUri: PartialHelpLink);

    public static readonly DiagnosticDescriptor EntityMustBeAClass = new(
        id: TargetKindId,
        title: TargetKindTitle,
        messageFormat: "'{0}' is a struct, but [Entity] applies only to a class or record class; declare it as a class or record class, or remove [Entity]",
        category: TargetKindCategory,
        defaultSeverity: TargetKindSeverity,
        isEnabledByDefault: true,
        description: TargetKindDescription,
        helpLinkUri: TargetKindHelpLink);

    /// <summary>DBENT002 for a static class.</summary>
    public static readonly DiagnosticDescriptor EntityMustNotBeStatic = new(
        id: TargetKindId,
        title: TargetKindTitle,
        messageFormat: "'{0}' is a static class, but [Entity] applies only to a class or record class that can have instances; remove the static modifier, or remove [Entity]",
        category: TargetKindCategory,
        defaultSeverity: TargetKindSeverity,
        isEnabledByDefault: true,
        description: TargetKindDescription,
        helpLinkUri: TargetKindHelpLink);

    public static readonly DiagnosticDescriptor LanguageVersionTooLow = new(
        id: "DBENT003",
        title: "DreamBig.Entities needs C# 8 or later",
        messageFormat: "The Entity '{0}' needs C# 8 or later, but the project uses C# {1}; set LangVersion to 8.0 or later",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The members DreamBig.Entities generates use nullable reference types, which need C# 8 or later, so it generates nothing for an Entity in a project on an older C# version.",
        helpLinkUri: HelpLinkBase + "DBENT003.md");

    public static readonly DiagnosticDescriptor EntityMustNotBeFileLocal = new(
        id: FileLocalId,
        title: FileLocalTitle,
        messageFormat: "The Entity '{0}' is file-local, so DreamBig.Entities cannot add its members; remove the file modifier, for example by declaring it internal",
        category: FileLocalCategory,
        defaultSeverity: FileLocalSeverity,
        isEnabledByDefault: true,
        description: FileLocalDescription,
        helpLinkUri: FileLocalHelpLink);

    /// <summary>DBENT004 for a containing type of a nested Entity, so the message names both types.</summary>
    public static readonly DiagnosticDescriptor ContainingTypeMustNotBeFileLocal = new(
        id: FileLocalId,
        title: FileLocalTitle,
        messageFormat: "Type '{0}' is file-local, so DreamBig.Entities cannot add the members of the Entity '{1}'; remove the file modifier, for example by declaring it internal",
        category: FileLocalCategory,
        defaultSeverity: FileLocalSeverity,
        isEnabledByDefault: true,
        description: FileLocalDescription,
        helpLinkUri: FileLocalHelpLink);

    public static readonly DiagnosticDescriptor UnsupportedTimestampType = new(
        id: TimestampTypeId,
        title: TimestampTypeTitle,
        messageFormat: "The Entity '{0}' has TimestampType '{1}', but timestamps can only be System.DateTimeOffset or System.DateTime; use one of those types",
        category: TimestampTypeCategory,
        defaultSeverity: TimestampTypeSeverity,
        isEnabledByDefault: true,
        description: TimestampTypeDescription,
        helpLinkUri: TimestampTypeHelpLink);

    /// <summary>DBENT005 for the Entity defaults, which belong to no one Entity.</summary>
    public static readonly DiagnosticDescriptor UnsupportedDefaultTimestampType = new(
        id: TimestampTypeId,
        title: TimestampTypeTitle,
        messageFormat: "The Entity defaults have TimestampType '{0}', but timestamps can only be System.DateTimeOffset or System.DateTime; use one of those types",
        category: TimestampTypeCategory,
        defaultSeverity: TimestampTypeSeverity,
        isEnabledByDefault: true,
        description: TimestampTypeDescription,
        helpLinkUri: TimestampTypeHelpLink);

    public static readonly DiagnosticDescriptor InvalidNameTemplate = new(
        id: NameTemplateId,
        title: NameTemplateTitle,
        messageFormat: "The Entity '{0}' has {1} '{2}', which does not give a valid C# identifier; use only letters, digits and underscores, with no digit first, and '{{Entity}}' for the Entity's name",
        category: NameTemplateCategory,
        defaultSeverity: NameTemplateSeverity,
        isEnabledByDefault: true,
        description: NameTemplateDescription,
        helpLinkUri: NameTemplateHelpLink);

    /// <summary>DBENT006 for the Entity defaults, which belong to no one Entity.</summary>
    public static readonly DiagnosticDescriptor InvalidDefaultNameTemplate = new(
        id: NameTemplateId,
        title: NameTemplateTitle,
        messageFormat: "The Entity defaults have {0} '{1}', which does not give a valid C# identifier; use only letters, digits and underscores, with no digit first, and '{{Entity}}' for the Entity's name",
        category: NameTemplateCategory,
        defaultSeverity: NameTemplateSeverity,
        isEnabledByDefault: true,
        description: NameTemplateDescription,
        helpLinkUri: NameTemplateHelpLink);

    public static readonly DiagnosticDescriptor UnavailableInit = new(
        id: InitId,
        title: InitTitle,
        messageFormat: "The Entity '{0}' has SetterAccess 'Init', which needs {1}; add what is missing or choose another SetterAccess",
        category: InitCategory,
        defaultSeverity: InitSeverity,
        isEnabledByDefault: true,
        description: InitDescription,
        helpLinkUri: InitHelpLink);

    /// <summary>DBENT007 for the Entity defaults, which belong to no one Entity.</summary>
    public static readonly DiagnosticDescriptor UnavailableDefaultInit = new(
        id: InitId,
        title: InitTitle,
        messageFormat: "The Entity defaults have SetterAccess 'Init', which needs {0}; add what is missing or choose another SetterAccess",
        category: InitCategory,
        defaultSeverity: InitSeverity,
        isEnabledByDefault: true,
        description: InitDescription,
        helpLinkUri: InitHelpLink);

    /// <summary>One warning for every member the Entity already has, reported on the Entity.</summary>
    public static readonly DiagnosticDescriptor MembersAlreadyDeclared = new(
        id: "DBENT008",
        title: "The Entity already has a member that DreamBig.Entities would generate",
        messageFormat: "The Entity '{0}' already has {1}, which DreamBig.Entities therefore does not generate; remove your own declaration to get the generated member, or use a Name template to give the generated member another name",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A member the Entity declares or inherits, with the name and type of one DreamBig.Entities would generate, takes its place: it is not generated, and the Member group's interface reaches the existing member. When the Entity implements the interface's member explicitly itself, the interface uses that one, and the existing member can have any type.",
        helpLinkUri: HelpLinkBase + "DBENT008.md");

    public static readonly DiagnosticDescriptor MemberHasAnotherType = new(
        id: UnusableMemberId,
        title: UnusableMemberTitle,
        messageFormat: "The Entity '{0}' already has a member '{1}' of type '{2}', but the generated member of that name has type '{3}'; change the type of either one so they match, or use a Name template to give the generated member another name",
        category: UnusableMemberCategory,
        defaultSeverity: UnusableMemberSeverity,
        isEnabledByDefault: true,
        description: UnusableMemberDescription,
        helpLinkUri: UnusableMemberHelpLink);

    /// <summary>DBENT009 for a member that is read-only, init-only, static, or not a property or field at all.</summary>
    public static readonly DiagnosticDescriptor MemberCannotBeSet = new(
        id: UnusableMemberId,
        title: UnusableMemberTitle,
        messageFormat: "The Entity '{0}' already has a member '{1}', but it cannot take the place of the generated member of that name because the Entity cannot both read and set it; make it a property with get and set accessors, or use a Name template to give the generated member another name",
        category: UnusableMemberCategory,
        defaultSeverity: UnusableMemberSeverity,
        isEnabledByDefault: true,
        description: UnusableMemberDescription,
        helpLinkUri: UnusableMemberHelpLink);

    /// <summary>DBENT009 for a member of the generated member's type, which the generator could not see. Only <see cref="UnseenTypeAnalyzer"/> reports it.</summary>
    public static readonly DiagnosticDescriptor MemberNeedsUnseenUsing = new(
        id: UnusableMemberId,
        title: UnusableMemberTitle,
        messageFormat: "The Entity '{0}' already has a member '{1}' with the generated member's type '{2}', but DreamBig.Entities cannot see that because the type needs a global using that another source generator emits; " + GlobalUsingAdvice,
        category: UnusableMemberCategory,
        defaultSeverity: UnusableMemberSeverity,
        isEnabledByDefault: true,
        description: UnusableMemberDescription,
        helpLinkUri: UnusableMemberHelpLink);

    public static readonly DiagnosticDescriptor ConflictsWithBaseEntity = new(
        id: "DBENT010",
        title: "A setting conflicts with a Member group of the base Entity",
        messageFormat: "The Entity '{0}' sets {1}, which gives '{2}', but its base Entity '{3}' already has '{4}'; remove {1} from '{0}', or change it on '{3}' instead",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "An Entity that derives from another Entity inherits its Member groups, so it cannot give their members another type or name. The Entity keeps the members it inherits, and the Member groups its base Entity lacks are still generated.",
        helpLinkUri: HelpLinkBase + "DBENT010.md");

    public static readonly DiagnosticDescriptor OptOutHasNoEffect = new(
        id: NoEffectId,
        title: NoEffectTitle,
        messageFormat: "The Entity '{0}' sets {1} to false, which has no effect because its base Entity '{2}' has that Member group; remove {1} from '{0}', or set it to false on '{2}' instead",
        category: NoEffectCategory,
        defaultSeverity: NoEffectSeverity,
        isEnabledByDefault: true,
        description: NoEffectDescription,
        helpLinkUri: NoEffectHelpLink);

    /// <summary>DBENT011 for Id equality, which a derived Entity can switch neither on nor off.</summary>
    public static readonly DiagnosticDescriptor IdEqualityHasNoEffect = new(
        id: NoEffectId,
        title: NoEffectTitle,
        messageFormat: "The Entity '{0}' sets UseIdEquality to {1}, which has no effect because the topmost Entity '{2}' decides it for the whole hierarchy; remove UseIdEquality from '{0}', or set it to {1} on '{2}' instead",
        category: NoEffectCategory,
        defaultSeverity: NoEffectSeverity,
        isEnabledByDefault: true,
        description: NoEffectDescription,
        helpLinkUri: NoEffectHelpLink);

    public static readonly DiagnosticDescriptor IdEqualityOnRecord = new(
        id: "DBENT012",
        title: "A record cannot have Id equality",
        messageFormat: "The Entity '{0}' is a record, so it cannot have Id equality; set UseIdEquality to false for it, or declare it as a class",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A record has value equality: two records are equal when all their values are. Id equality would silently replace that, so DreamBig.Entities does not generate it on a record.",
        helpLinkUri: HelpLinkBase + "DBENT012.md");

    public static readonly DiagnosticDescriptor IdEqualityWithoutIdentity = new(
        id: "DBENT013",
        title: "Id equality needs the Identity Member group",
        messageFormat: "The Entity '{0}' has Id equality but no Id to compare; set UseId to true for it, or UseIdEquality to false",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Id equality compares two Entities by the Id from the Identity Member group, so an Entity that switches Identity off cannot have it.",
        helpLinkUri: HelpLinkBase + "DBENT013.md");

    public static readonly DiagnosticDescriptor EqualityAlreadyDeclared = new(
        id: "DBENT014",
        title: "The Entity already has something that is in the way of Id equality",
        messageFormat: "The Entity '{0}' already has {1}, so DreamBig.Entities generates no Id equality for it; remove or rename your own to get the generated one, or set UseIdEquality to false",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "An Equals, GetHashCode, == or != that the Entity declares, or an Equals or GetHashCode it inherits from a base class, is kept. DreamBig.Entities then generates no part of Id equality, because a mix of the two would not be consistent. The same goes for a type parameter, another member or an Entity with the name of one of them, which leaves no room for the generated one.",
        helpLinkUri: HelpLinkBase + "DBENT014.md");

    public static readonly DiagnosticDescriptor UnusableMemberType = new(
        id: MemberTypeId,
        title: MemberTypeTitle,
        messageFormat: "The Entity '{0}' has {1} '{2}', which a generated member cannot have because {3}; use another type",
        category: MemberTypeCategory,
        defaultSeverity: MemberTypeSeverity,
        isEnabledByDefault: true,
        description: MemberTypeDescription,
        helpLinkUri: MemberTypeHelpLink);

    /// <summary>DBENT015 for the Entity defaults, which belong to no one Entity.</summary>
    public static readonly DiagnosticDescriptor UnusableDefaultMemberType = new(
        id: MemberTypeId,
        title: MemberTypeTitle,
        messageFormat: "The Entity defaults have {0} '{1}', which a generated member cannot have because {2}; use another type",
        category: MemberTypeCategory,
        defaultSeverity: MemberTypeSeverity,
        isEnabledByDefault: true,
        description: MemberTypeDescription,
        helpLinkUri: MemberTypeHelpLink);

    /// <summary>DBENT015 for a type that members of another Entity might have.</summary>
    public static readonly DiagnosticDescriptor InaccessibleMemberType = new(
        id: MemberTypeId,
        title: MemberTypeTitle,
        messageFormat: "The Entity '{0}' has {1} '{2}', which its generated members cannot have because {3}, or use another type",
        category: MemberTypeCategory,
        defaultSeverity: MemberTypeSeverity,
        isEnabledByDefault: true,
        description: MemberTypeDescription,
        helpLinkUri: MemberTypeHelpLink);

    /// <summary>As <see cref="InaccessibleMemberType"/>, for a type from the Entity defaults.</summary>
    public static readonly DiagnosticDescriptor InaccessibleDefaultMemberType = new(
        id: MemberTypeId,
        title: MemberTypeTitle,
        messageFormat: "The Entity '{0}' has {1} '{2}' from the Entity defaults, which its generated members cannot have because {3}, or set {1} on '{0}' itself",
        category: MemberTypeCategory,
        defaultSeverity: MemberTypeSeverity,
        isEnabledByDefault: true,
        description: MemberTypeDescription,
        helpLinkUri: MemberTypeHelpLink);

    /// <summary>As <see cref="InaccessibleMemberType"/>, for a type that a base Entity decides.</summary>
    public static readonly DiagnosticDescriptor InaccessibleInheritedMemberType = new(
        id: MemberTypeId,
        title: MemberTypeTitle,
        messageFormat: "The Entity '{0}' has {1} '{2}' from its base Entity '{4}', which its generated members cannot have because {3}, or change {1} for '{4}'",
        category: MemberTypeCategory,
        defaultSeverity: MemberTypeSeverity,
        isEnabledByDefault: true,
        description: MemberTypeDescription,
        helpLinkUri: MemberTypeHelpLink);

    public static readonly DiagnosticDescriptor UnusableMemberName = new(
        id: "DBENT016",
        title: "A generated member cannot have the name from a Name template",
        messageFormat: "The Entity '{0}' cannot have a member named '{1}' from {2}, because {3}; use a Name template to choose another name",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A name that is a valid identifier can still be one that the Entity cannot give a generated member: the name of another generated member or of an accessor, the Entity's own name or that of its type parameter, an operator of Id equality, or Clone on a record. The same goes for a name whose accessors, such as get_Id, would have a name that is taken.",
        helpLinkUri: HelpLinkBase + "DBENT016.md");

    public static readonly DiagnosticDescriptor UnseenSettingType = new(
        id: UnseenTypeId,
        title: UnseenTypeTitle,
        messageFormat: "The Entity '{0}' has {1} '{2}', but DreamBig.Entities {3} because the setting needs a {4} that another source generator emits, which DreamBig.Entities cannot see; {5}",
        category: UnseenTypeCategory,
        defaultSeverity: UnseenTypeSeverity,
        isEnabledByDefault: true,
        description: UnseenTypeDescription,
        helpLinkUri: UnseenTypeHelpLink);

    /// <summary>DBENT017 for the Entity defaults, which belong to no one Entity.</summary>
    public static readonly DiagnosticDescriptor UnseenDefaultSettingType = new(
        id: UnseenTypeId,
        title: UnseenTypeTitle,
        messageFormat: "The Entity defaults have {0} '{1}', but DreamBig.Entities {2} because the setting needs a {3} that another source generator emits, which DreamBig.Entities cannot see; {4}",
        category: UnseenTypeCategory,
        defaultSeverity: UnseenTypeSeverity,
        isEnabledByDefault: true,
        description: UnseenTypeDescription,
        helpLinkUri: UnseenTypeHelpLink);

    /// <summary>
    /// Every descriptor, for a problem stored as data in a pipeline model: it holds a descriptor's index here, not its
    /// ID, since DBENT001, DBENT002, DBENT004 to DBENT007, DBENT009, DBENT011, DBENT015 and DBENT017 each have several messages.
    /// </summary>
    public static ImmutableArray<DiagnosticDescriptor> All { get; } =
    [
        EntityMustBePartial,
        ContainingTypeMustBePartial,
        EntityMustBeAClass,
        EntityMustNotBeStatic,
        LanguageVersionTooLow,
        EntityMustNotBeFileLocal,
        ContainingTypeMustNotBeFileLocal,
        UnsupportedTimestampType,
        UnsupportedDefaultTimestampType,
        InvalidNameTemplate,
        InvalidDefaultNameTemplate,
        UnavailableInit,
        UnavailableDefaultInit,
        MembersAlreadyDeclared,
        MemberHasAnotherType,
        MemberCannotBeSet,
        MemberNeedsUnseenUsing,
        ConflictsWithBaseEntity,
        OptOutHasNoEffect,
        IdEqualityHasNoEffect,
        IdEqualityOnRecord,
        IdEqualityWithoutIdentity,
        EqualityAlreadyDeclared,
        UnusableMemberType,
        UnusableDefaultMemberType,
        InaccessibleMemberType,
        InaccessibleDefaultMemberType,
        InaccessibleInheritedMemberType,
        UnusableMemberName,
        UnseenSettingType,
        UnseenDefaultSettingType,
    ];
}
