using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PowerSave.Domain.Entities;
using PowerSave.Domain.Enums;

namespace PowerSave.Infrastructure.Persistence;

internal static class DeviceQuestionsSeeder
{
    public static async Task SyncDeviceQuestionsAsync(PowerSaveDbContext context)
    {
        var desired = BuildQuestions();
        var existing = await context.DeviceQuestions.ToListAsync();
        var existingKeys = existing
            .Select(q => $"{q.DeviceCode}:{q.QuestionKey}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var toAdd = desired
            .Where(q => !existingKeys.Contains($"{q.DeviceCode}:{q.QuestionKey}"))
            .ToList();

        if (toAdd.Count > 0)
        {
            context.DeviceQuestions.AddRange(toAdd);
            await context.SaveChangesAsync();
        }
    }

    private static List<DeviceQuestion> BuildQuestions()
    {
        var list = new List<DeviceQuestion>();

        void Add(
            string code, string deviceAr, string catAr, string? variants,
            string key, int order, string textAr, string textEn,
            DeviceQuestionInputType type, string? unitAr = null, string? unitEn = null,
            string[]? options = null, string? dependsOnKey = null, string? dependsOnVal = null)
        {
            list.Add(new DeviceQuestion
            {
                Id = Guid.NewGuid(),
                DeviceCode = code,
                DeviceNameAr = deviceAr,
                CategoryNameAr = catAr,
                VariantsNoteAr = variants,
                QuestionKey = key,
                DisplayOrder = order,
                QuestionTextAr = textAr,
                QuestionTextEn = textEn,
                InputType = type,
                UnitAr = unitAr,
                UnitEn = unitEn,
                OptionsJson = options is null ? null : JsonSerializer.Serialize(options),
                DependsOnQuestionKey = dependsOnKey,
                DependsOnValue = dependsOnVal
            });
        }

        // التبريد
        Add("D001", "ثلاجة", "التبريد", null, "Q1", 1, "نوع الثلاجة؟", "Refrigerator type?",
            DeviceQuestionInputType.SingleChoice, options: ["عادية", "نوفروست"]);
        Add("D001", "ثلاجة", "التبريد", null, "Q2", 2, "عدد الأبواب؟", "Number of doors?",
            DeviceQuestionInputType.SingleChoice, options: ["باب واحد", "بابين"]);

        // D002 (ديب فريزر): لا توجد أسئلة إضافية

        // التكييف والتهوية
        Add("D003", "تكييف هواء", "التكييف والتهوية", "إنفرتر / عادي (غير إنفرتر)؛ السعة اختيارية", "Q1", 1,
            "ساعات التشغيل في اليوم؟", "Operating hours per day?", DeviceQuestionInputType.Number, "ساعة/يوم", "hours/day");
        Add("D003", "تكييف هواء", "التكييف والتهوية", "إنفرتر / عادي (غير إنفرتر)؛ السعة اختيارية", "Q2", 2,
            "يعمل كام يوم في الأسبوع؟", "Operating days per week?", DeviceQuestionInputType.Number, "يوم/أسبوع", "days/week");

        Add("D004", "مروحة سقف", "التكييف والتهوية", "مروحة سقف", "Q1", 1,
            "تعمل كام ساعة في اليوم؟", "Operating hours per day?", DeviceQuestionInputType.Number, "ساعة/يوم", "hours/day");
        Add("D004", "مروحة سقف", "التكييف والتهوية", "مروحة سقف", "Q2", 2,
            "تعمل كام يوم في الأسبوع؟", "Operating days per week?", DeviceQuestionInputType.Number, "يوم/أسبوع", "days/week");

        Add("D005", "مروحة عمود أو مكتب", "التكييف والتهوية", "عمود / مكتب", "Q1", 1,
            "تعمل كام ساعة في اليوم؟", "Operating hours per day?", DeviceQuestionInputType.Number, "ساعة/يوم", "hours/day");
        Add("D005", "مروحة عمود أو مكتب", "التكييف والتهوية", "عمود / مكتب", "Q2", 2,
            "تعمل كام يوم في الأسبوع؟", "Operating days per week?", DeviceQuestionInputType.Number, "يوم/أسبوع", "days/week");

        // Added per team decision: D047 Electric Space Heater
        Add("D047", "دفاية كهربائية", "التكييف والتهوية", "زيت / مروحة / شمع", "Q1", 1,
            "تعمل كام ساعة في اليوم؟", "Operating hours per day?", DeviceQuestionInputType.Number, "ساعة/يوم", "hours/day");
        Add("D047", "دفاية كهربائية", "التكييف والتهوية", "زيت / مروحة / شمع", "Q2", 2,
            "تعمل كام يوم في الأسبوع؟", "Operating days per week?", DeviceQuestionInputType.Number, "يوم/أسبوع", "days/week");

        // الشاشات والترفيه
        Add("D006", "تلفزيون عادي", "الشاشات والترفيه", "LED / LCD / Smart TV", "Q1", 1,
            "يعمل كام ساعة في اليوم؟", "Operating hours per day?", DeviceQuestionInputType.Number, "ساعة/يوم", "hours/day");
        Add("D006", "تلفزيون عادي", "الشاشات والترفيه", "LED / LCD / Smart TV", "Q2", 2,
            "يُستخدم كام يوم في الأسبوع؟", "Days used per week?", DeviceQuestionInputType.Number, "يوم/أسبوع", "days/week");
        Add("D006", "تلفزيون عادي", "الشاشات والترفيه", "LED / LCD / Smart TV", "Q3", 3,
            "هل له ريسيفر؟", "Does it have a satellite receiver?", DeviceQuestionInputType.Boolean);
        Add("D006", "تلفزيون عادي", "الشاشات والترفيه", "LED / LCD / Smart TV", "Q4", 4,
            "هل يبقى الريسيفر متصلاً بالكهرباء بعد إغلاق التلفزيون؟", "Does the receiver stay plugged in after turning off the TV?",
            DeviceQuestionInputType.Boolean, dependsOnKey: "Q3", dependsOnVal: "true");

        Add("D046", "تلفزيون قديم", "الشاشات والترفيه", "CRT", "Q1", 1,
            "يعمل كام ساعة في اليوم؟", "Operating hours per day?", DeviceQuestionInputType.Number, "ساعة/يوم", "hours/day");
        Add("D046", "تلفزيون قديم", "الشاشات والترفيه", "CRT", "Q2", 2,
            "يُستخدم كام يوم في الأسبوع؟", "Days used per week?", DeviceQuestionInputType.Number, "يوم/أسبوع", "days/week");

        Add("D008", "جهاز ألعاب إلكترونية", "الشاشات والترفيه", "PlayStation / Xbox / غيره", "Q1", 1,
            "متوسط ساعات الاستخدام في اليوم؟", "Average usage hours per day?", DeviceQuestionInputType.Number, "ساعة/يوم", "hours/day");
        Add("D008", "جهاز ألعاب إلكترونية", "الشاشات والترفيه", "PlayStation / Xbox / غيره", "Q2", 2,
            "يُستخدم كام يوم في الأسبوع؟", "Days used per week?", DeviceQuestionInputType.Number, "يوم/أسبوع", "days/week");

        // الإضاءة (D009 / D010 questions removed per team decision)

        // الغسيل والتنظيف (D012 removed per team decision)
        Add("D011", "غسالة ملابس", "الغسيل والتنظيف", "أوتوماتيك تحميل أمامي / تحميل علوي / نصف أوتوماتيك", "Q1", 1,
            "بتعملوا كام دورة غسيل في الأسبوع؟", "Wash cycles per week?", DeviceQuestionInputType.Number, "دورة/أسبوع", "cycles/week");

        Add("D013", "مكواة جافة", "الغسيل والتنظيف", null, "Q1", 1,
            "تُستخدم كام مرة في الأسبوع؟", "Times used per week?", DeviceQuestionInputType.Number, "مرة/أسبوع", "times/week");
        Add("D013", "مكواة جافة", "الغسيل والتنظيف", null, "Q2", 2,
            "متوسط مدة الاستخدام كام دقيقة؟", "Average minutes per session?", DeviceQuestionInputType.Number, "دقيقة/مرة", "minutes/session");

        Add("D040", "مكواة بخار", "الغسيل والتنظيف", "محمول / عمودي", "Q1", 1,
            "تُستخدم كام مرة في الأسبوع؟", "Times used per week?", DeviceQuestionInputType.Number, "مرة/أسبوع", "times/week");
        Add("D040", "مكواة بخار", "الغسيل والتنظيف", "محمول / عمودي", "Q2", 2,
            "متوسط مدة الاستخدام كام دقيقة؟", "Average minutes per session?", DeviceQuestionInputType.Number, "دقيقة/مرة", "minutes/session");

        Add("D014", "مكنسة كهربائية", "الغسيل والتنظيف", "سلكية / لاسلكية", "Q1", 1,
            "تُستخدم كام مرة في الأسبوع؟", "Times used per week?", DeviceQuestionInputType.Number, "مرة/أسبوع", "times/week");
        Add("D014", "مكنسة كهربائية", "الغسيل والتنظيف", "سلكية / لاسلكية", "Q2", 2,
            "متوسط مدة الاستخدام كام دقيقة؟", "Average minutes per session?", DeviceQuestionInputType.Number, "دقيقة/مرة", "minutes/session");

        // المطبخ
        Add("D015", "بوتاجاز غاز", "المطبخ", null, "Q1", 1,
            "إشعال ذاتي أم يدوي؟", "Auto-ignition or manual?", DeviceQuestionInputType.SingleChoice, options: ["إشعال ذاتي", "إشعال يدوي"]);

        Add("D016", "فرن كهربائي", "المطبخ", "فرن كهربائي مستقل / فرن صغير", "Q1", 1,
            "يُستخدم كام مرة في الأسبوع؟", "Times used per week?", DeviceQuestionInputType.Number, "مرة/أسبوع", "times/week");
        Add("D016", "فرن كهربائي", "المطبخ", "فرن كهربائي مستقل / فرن صغير", "Q2", 2,
            "متوسط مدة الاستخدام كام دقيقة؟", "Average minutes per session?", DeviceQuestionInputType.Number, "دقيقة/مرة", "minutes/session");

        Add("D017", "ميكروويف", "المطبخ", "أحجام وقدرات مختلفة", "Q1", 1,
            "يُستخدم كام مرة في اليوم؟", "Times used per day?", DeviceQuestionInputType.Number, "مرة/يوم", "times/day");
        Add("D017", "ميكروويف", "المطبخ", "أحجام وقدرات مختلفة", "Q2", 2,
            "متوسط مدة الاستخدام في المرة كام دقيقة؟", "Average minutes per use?", DeviceQuestionInputType.Number, "دقيقة/مرة", "minutes/use");

        Add("D018", "غلاية مياه كهربائية (كاتل)", "المطبخ", "أحجام وقدرات مختلفة", "Q1", 1,
            "تُستخدم كام مرة في اليوم؟", "Boils per day?", DeviceQuestionInputType.Number, "مرة/يوم", "times/day");

        Add("D019", "قلاية هوائية (إير فراير)", "المطبخ", "أحجام وسعات مختلفة", "Q1", 1,
            "تُستخدم كام مرة في الأسبوع؟", "Times used per week?", DeviceQuestionInputType.Number, "مرة/أسبوع", "times/week");
        Add("D019", "قلاية هوائية (إير فراير)", "المطبخ", "أحجام وسعات مختلفة", "Q2", 2,
            "متوسط مدة الاستخدام كام دقيقة؟", "Average minutes per session?", DeviceQuestionInputType.Number, "دقيقة/مرة", "minutes/session");

        Add("D020", "خلاط كهربائي", "المطبخ", "خلاط إبريق", "Q1", 1,
            "يُستخدم كام مرة في اليوم؟", "Times used per day?", DeviceQuestionInputType.Number, "مرة/يوم", "times/day");

        Add("D021", "هاند بلندر", "المطبخ", "خلاط يدوي", "Q1", 1,
            "يُستخدم كام مرة في الأسبوع؟", "Times used per week?", DeviceQuestionInputType.Number, "مرة/أسبوع", "times/week");

        Add("D022", "كبة / محضرة طعام", "المطبخ", "كبة صغيرة / محضرة طعام متعددة الوظائف", "Q1", 1,
            "تُستخدم كام مرة في الأسبوع؟", "Times used per week?", DeviceQuestionInputType.Number, "مرة/أسبوع", "times/week");

        Add("D024", "ماكينة قهوة", "المطبخ", "إسبريسو / كبسولات / فلتر", "Q1", 1,
            "تُستخدم كام مرة في اليوم؟", "Cups/uses per day?", DeviceQuestionInputType.Number, "مرة/يوم", "times/day");

        Add("D026", "غسالة أطباق", "المطبخ", "أحجام وسعات مختلفة", "Q1", 1,
            "كام دورة تشغيل في الأسبوع؟", "Dishwasher cycles per week?", DeviceQuestionInputType.Number, "دورة/أسبوع", "cycles/week");

        // المياه والتسخين
        Add("D027", "سخان مياه كهربائي", "المياه والتسخين", "سخان تخزين (تانك) / سخان فوري", "Q1", 1,
            "يفضل في وضع التشغيل كام ساعة في اليوم؟", "Operating hours per day?", DeviceQuestionInputType.Number, "ساعة/يوم", "hours/day");
        Add("D027", "سخان مياه كهربائي", "المياه والتسخين", "سخان تخزين (تانك) / سخان فوري", "Q2", 2,
            "يعمل كام يوم في الأسبوع؟", "Operating days per week?", DeviceQuestionInputType.Number, "يوم/أسبوع", "days/week");

        Add("D028", "مبرد مياه", "المياه والتسخين", "بارد فقط / ساخن وبارد", "Q1", 1,
            "يفضل متصلاً بالكهرباء طوال اليوم؟", "Stays plugged in all day?", DeviceQuestionInputType.Boolean);

        // المياه
        Add("D029", "فلتر مياه", "المياه", "فلتر عادي بدون كهرباء / فلتر كهربائي بمضخة", "Q1", 1,
            "هل الفلتر يحتاج توصيلاً بالكهرباء؟", "Does the water filter require electricity?", DeviceQuestionInputType.Boolean);

        Add("D030", "موتور مياه / مضخة مياه", "المياه", "قدرات وأحجام مختلفة", "Q1", 1,
            "يعمل كام ساعة تقريباً في اليوم؟", "Approximate operating hours per day?", DeviceQuestionInputType.Number, "ساعة/يوم", "hours/day");
        Add("D030", "موتور مياه / مضخة مياه", "المياه", "قدرات وأحجام مختلفة", "Q2", 2,
            "يعمل كام يوم في الأسبوع؟", "Operating days per week?", DeviceQuestionInputType.Number, "يوم/أسبوع", "days/week");

        // العناية الشخصية
        Add("D031", "مجفف شعر (استشوار)", "العناية الشخصية", "قدرات ومستويات حرارة مختلفة", "Q1", 1,
            "يُستخدم كام مرة في الأسبوع؟", "Times used per week?", DeviceQuestionInputType.Number, "مرة/أسبوع", "times/week");
        Add("D031", "مجفف شعر (استشوار)", "العناية الشخصية", "قدرات ومستويات حرارة مختلفة", "Q2", 2,
            "متوسط مدة الاستخدام كام دقيقة؟", "Average minutes per use?", DeviceQuestionInputType.Number, "دقيقة/مرة", "minutes/use");

        Add("D032", "مكواة شعر", "العناية الشخصية", "مكواة فرد / بيبي ليس", "Q1", 1,
            "تُستخدم كام مرة في الأسبوع؟", "Times used per week?", DeviceQuestionInputType.Number, "مرة/أسبوع", "times/week");
        Add("D032", "مكواة شعر", "العناية الشخصية", "مكواة فرد / بيبي ليس", "Q2", 2,
            "متوسط مدة الاستخدام كام دقيقة؟", "Average minutes per use?", DeviceQuestionInputType.Number, "دقيقة/مرة", "minutes/use");

        Add("D033", "ماكينة حلاقة / تشذيب", "العناية الشخصية", "ماكينة حلاقة / ماكينة تشذيب شعر", "Q1", 1,
            "تشحن كام مرة في الشهر؟", "Charges per month?", DeviceQuestionInputType.Number, "مرة/شهر", "charges/month");

        Add("D034", "فرشاة أسنان كهربائية", "العناية الشخصية", "قابلة للشحن", "Q1", 1,
            "كم مرة تُشحن تقريباً في الشهر؟", "Approximate charges per month?", DeviceQuestionInputType.Number, "مرة/شهر", "charges/month");

        // الكمبيوتر والأجهزة المكتبية (D036 kept per team decision)
        Add("D036", "تجميعة كمبيوتر", "الكمبيوتر والأجهزة المكتبية", "كيسة فقط / كيسة مع شاشة", "Q1", 1,
            "يُستخدم كام ساعة في اليوم؟", "Usage hours per day?", DeviceQuestionInputType.Number, "ساعة/يوم", "hours/day");
        Add("D036", "تجميعة كمبيوتر", "الكمبيوتر والأجهزة المكتبية", "كيسة فقط / كيسة مع شاشة", "Q2", 2,
            "يُستخدم كام يوم في الأسبوع؟", "Days used per week?", DeviceQuestionInputType.Number, "يوم/أسبوع", "days/week");
        Add("D036", "تجميعة كمبيوتر", "الكمبيوتر والأجهزة المكتبية", "كيسة فقط / كيسة مع شاشة", "Q3", 3,
            "هل الشاشة محسوبة ضمن الجهاز؟", "Is the monitor included with the PC?", DeviceQuestionInputType.Boolean);

        Add("D037", "شاشة كمبيوتر", "الكمبيوتر والأجهزة المكتبية", "LCD / LED", "Q1", 1,
            "تعمل كام ساعة في اليوم؟", "Operating hours per day?", DeviceQuestionInputType.Number, "ساعة/يوم", "hours/day");
        Add("D037", "شاشة كمبيوتر", "الكمبيوتر والأجهزة المكتبية", "LCD / LED", "Q2", 2,
            "تُستخدم كام يوم في الأسبوع؟", "Days used per week?", DeviceQuestionInputType.Number, "يوم/أسبوع", "days/week");

        // الشبكة والاتصالات
        Add("D038", "راوتر إنترنت", "الشبكة والاتصالات", "راوتر منزلي", "Q1", 1,
            "يفضل متصلاً بالكهرباء طوال اليوم؟", "Stays plugged in all day?", DeviceQuestionInputType.Boolean);

        Add("D039", "شاحن لابتوب", "الشبكة والاتصالات", "عادي / USB-C", "Q1", 1,
            "كم مرة يُستخدم للشحن في اليوم؟", "Charges per day?", DeviceQuestionInputType.Number, "مرة/يوم", "times/day");
        Add("D039", "شاحن لابتوب", "الشبكة والاتصالات", "عادي / USB-C", "Q2", 2,
            "متوسط مدة توصيله بالجهاز كام دقيقة؟", "Average minutes plugged in per charge?", DeviceQuestionInputType.Number, "دقيقة/مرة", "minutes/use");

        // الأجهزة المنزلية الأخرى
        Add("D041", "شفاط", "الأجهزة المنزلية الأخرى", "حمام / مطبخ", "Q1", 1,
            "تعمل كام ساعة في اليوم؟", "Operating hours per day?", DeviceQuestionInputType.Number, "ساعة/يوم", "hours/day");
        Add("D041", "شفاط", "الأجهزة المنزلية الأخرى", "حمام / مطبخ", "Q2", 2,
            "تعمل كام يوم في الأسبوع؟", "Operating days per week?", DeviceQuestionInputType.Number, "يوم/أسبوع", "days/week");

        return list;
    }
}
