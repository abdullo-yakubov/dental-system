namespace DentalLocal.Shared.Enums;

/// <summary>
/// Поверхности зуба как битовая маска — позволяет сохранить лечение нескольких поверхностей
/// одного зуба одной записью истории вместо отдельной записи на каждый код (см. ADR 010).
/// Единственный enum поверхностей в проекте (нет параллельного набора в Domain) — сознательное
/// решение, чтобы не повторить проблему двух рассинхронизированных enum'ов (Gender, PaymentMethod
/// и т.д.), уже отмеченную в docs/TZ_Audit_And_Completion_Plan.md.
/// </summary>
[Flags]
public enum ToothSurface : short
{
    None = 0,

    /// <summary>Мезиальная (M).</summary>
    Mesial = 1,

    /// <summary>Дистальная (D).</summary>
    Distal = 2,

    /// <summary>Окклюзионная/режущий край (O/I).</summary>
    Occlusal = 4,

    /// <summary>Вестибулярная/щёчная (V/B).</summary>
    Vestibular = 8,

    /// <summary>Оральная/нёбная/язычная (L).</summary>
    Lingual = 16,

    /// <summary>Корень/каналы — эндодонтия, отдельный режим от поверхностей коронки.</summary>
    Root = 32,

    /// <summary>Зуб целиком (коронка, удаление, имплант) — взаимоисключим с остальными флагами.</summary>
    Whole = 64,
}
