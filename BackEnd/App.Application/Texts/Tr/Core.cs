namespace App.Application.Texts.Tr
{
    /// <summary>The server's shared sentences in Turkish, by the keys of En/Core.cs.</summary>
    internal static class Core
    {
        public static readonly IReadOnlyDictionary<string, string> Words = new Dictionary<string, string>
        {
            ["common.signIn"] = "Devam etmek için giriş yapın.",
            ["common.notAllowed"] = "Bunu yapma yetkiniz yok. Bir yöneticiye başvurun.",
            ["common.processNotFound"] = "Süreç bulunamadı.",
            ["common.stepNotFound"] = "Adım bulunamadı.",
            ["common.taskNotFound"] = "Görev bulunamadı.",
            ["common.actionNotFound"] = "İşlem bulunamadı.",
            ["common.pathNotFound"] = "Yol bulunamadı.",
            ["common.fieldNotFound"] = "Alan bulunamadı.",
            ["common.personNotFound"] = "Kişi bulunamadı.",
            ["common.subProcessNotFound"] = "Alt süreç bulunamadı.",
            ["common.scheduleNotFound"] = "Zamanlama bulunamadı.",
            ["common.projectNotFound"] = "Proje bulunamadı.",
            ["common.cannotSeeProcess"] = "Bu süreci göremezsiniz.",
            ["common.cannotStartProcess"] = "Bu süreci başlatma yetkiniz yok.",
            ["common.cannotSeeProject"] = "Bu projeyi göremezsiniz. Proje sorumlusuna ya da bir yöneticiye başvurun.",
            ["common.chooseEditor"] = "Bu bilgisayarda kurulu bir düzenleyici seçin.",
            ["common.chooseFileFormat"] = "Bir dosya biçimi seçin.",
            ["common.devOnlyData"] = "Veri yalnızca geliştirme bilgisayarında bağlanabilir.",
            ["common.devOnlyButtons"] = "Düğmeler yalnızca geliştirme bilgisayarında eklenebilir.",
            ["common.devOnlyCode"] = "Kod yalnızca geliştirme bilgisayarında yazılabilir.",
            ["common.chooseLanguage"] = "Var olan dillerden birini seçin.",
            ["common.settingsNotMade"] = "Şirket ayarları henüz oluşturulmadı: sunucuyu yeniden başlatın.",
        };
    }
}
