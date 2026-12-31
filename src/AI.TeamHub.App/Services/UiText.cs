namespace AI.TeamHub.App.Services;

/// <summary>English and Arabic UI strings. Values written to YAML are never translated.</summary>
public static class UiText
{
    public static string Get(string key, bool arabic) =>
        Strings.TryGetValue(key, out var text) ? (arabic ? text.Ar : text.En) : key;

    private static readonly Dictionary<string, (string En, string Ar)> Strings = new()
    {
        ["nav.projects"] = ("Projects", "المشاريع"),
        ["nav.team"] = ("Team", "الفريق"),
        ["nav.settings"] = ("Settings", "الإعدادات"),
        ["top.noProject"] = ("No project open", "لا يوجد مشروع مفتوح"),
        ["top.theme"] = ("Switch theme", "تبديل المظهر"),
        ["home.title"] = ("Projects", "المشاريع"),
        ["home.subtitle"] = ("Open a project folder to manage its AI team.", "افتح مجلد مشروع لإدارة فريق الذكاء الاصطناعي الخاص به."),
        ["home.open"] = ("Open project folder", "فتح مجلد مشروع"),
        ["home.change"] = ("Change folder", "تغيير المجلد"),
        ["home.checking"] = ("Checking the project…", "جارٍ فحص المشروع…"),
        ["home.empty"] = ("No project is open yet.", "لم يتم فتح أي مشروع بعد."),
        ["home.details"] = ("Details", "التفاصيل"),
        ["home.start"] = ("Create team", "إنشاء فريق"),
        ["home.manage"] = ("Manage team", "إدارة الفريق"),
        ["home.recent"] = ("Recent projects", "المشاريع الأخيرة"),
        ["home.noRecent"] = ("Projects you open will appear here.", "ستظهر هنا المشاريع التي تفتحها."),
        ["home.error"] = ("Something went wrong", "حدث خطأ ما"),
        ["status.Ready"] = ("Ready", "جاهز"),
        ["status.NotFound"] = ("No team yet", "لا يوجد فريق بعد"),
        ["status.NeedsMigration"] = ("Needs migration", "يحتاج إلى ترحيل"),
        ["status.Partial"] = ("Incomplete", "غير مكتمل"),
        ["status.Conflict"] = ("Conflict", "تعارض"),
        ["help.Ready"] = ("The team files are in place.", "ملفات الفريق موجودة."),
        ["help.NotFound"] = ("Create a team to add the collaboration files. Existing files are never overwritten.", "أنشئ فريقًا لإضافة ملفات التعاون. لن تتم الكتابة فوق الملفات الموجودة."),
        ["help.NeedsMigration"] = ("This workspace uses an older layout and must be migrated before editing.", "تستخدم مساحة العمل هذه تنسيقًا قديمًا ويجب ترحيلها قبل التعديل."),
        ["help.Partial"] = ("Some required files are missing or invalid. No files were changed.", "بعض الملفات المطلوبة مفقودة أو غير صالحة. لم يتم تغيير أي ملف."),
        ["help.Conflict"] = ("Multiple or unsupported layouts were found. No files were changed.", "تم العثور على تنسيقات متعددة أو غير مدعومة. لم يتم تغيير أي ملف."),
        ["new.title"] = ("Create your AI team", "أنشئ فريق الذكاء الاصطناعي"),
        ["new.description"] = ("This adds the collaboration kit to the project. Existing files are never overwritten.", "سيضيف هذا حزمة التعاون إلى المشروع. لن تتم الكتابة فوق الملفات الموجودة."),
        ["new.name"] = ("Team name", "اسم الفريق"),
        ["new.files"] = ("Files to be created", "الملفات التي سيتم إنشاؤها"),
        ["new.conflicts"] = ("Cannot create safely. These paths already exist:", "لا يمكن الإنشاء بأمان. هذه المسارات موجودة بالفعل:"),
        ["new.cancel"] = ("Cancel", "إلغاء"),
        ["new.create"] = ("Create team", "إنشاء الفريق"),
        ["new.creating"] = ("Creating…", "جارٍ الإنشاء…"),
        ["settings.subtitle"] = ("Saved on this computer.", "تُحفظ على هذا الجهاز."),
        ["settings.theme"] = ("Theme", "المظهر"),
        ["settings.System"] = ("System", "النظام"),
        ["settings.Light"] = ("Light", "فاتح"),
        ["settings.Dark"] = ("Dark", "داكن"),
        ["settings.language"] = ("Language", "اللغة"),
        ["settings.reopen"] = ("Open the last project at startup", "فتح آخر مشروع عند بدء التشغيل"),
    };
}
