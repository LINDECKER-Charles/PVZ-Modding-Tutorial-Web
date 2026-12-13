using BoilerplateJWT.Infrastructure.Services.Application.I18n;

namespace BoilerplateJWT.Infrastructure.Services.External.Email.Templates
{
    /// <summary>
    /// Textes partagés par les e-mails d'une langue. Paramètres : <c>Greeting</c> {0} = pseudo,
    /// <c>Validity</c> {0} = minutes, <c>Note</c> {0} = adresse du destinataire,
    /// <c>Copyright</c> {0} = année. <c>Tagline</c> et <c>Copyright</c> reprennent
    /// <c>footer.tagline</c> et <c>footer.copyright</c> des catalogues du front.
    /// </summary>
    public sealed record CommonCopy(
        string Greeting,
        string GreetingAnonymous,
        string Validity,
        string FallbackHint,
        string Tagline,
        string Note,
        string Copyright);

    /// <summary>Textes propres à un e-mail ; <c>Subject</c> est préfixé par <c>App:Name</c>.</summary>
    public sealed record MessageCopy(
        string Subject,
        string Preheader,
        string Kicker,
        string Title,
        string Lead,
        IReadOnlyList<string> Body,
        string Action,
        string Notice);

    public sealed record LanguageCopy(CommonCopy Common, MessageCopy Verification, MessageCopy Reset);

    /// <summary>
    /// Catalogue des e-mails transactionnels, une entrée par langue de
    /// <see cref="SupportedLanguages"/> (ajouter une langue au site impose de l'ajouter ici).
    /// </summary>
    public static class EmailCopy
    {
        public static LanguageCopy For(string lang) =>
            Catalog.TryGetValue(lang, out LanguageCopy? copy) ? copy : Catalog[SupportedLanguages.Default];

        public static IReadOnlyCollection<string> Languages => Catalog.Keys.ToArray();

        private static readonly IReadOnlyDictionary<string, LanguageCopy> Catalog =
            new Dictionary<string, LanguageCopy>(StringComparer.OrdinalIgnoreCase)
            {
                ["en"] = new(
                    new CommonCopy(
                        Greeting: "Hi {0},",
                        GreetingAnonymous: "Hi there,",
                        Validity: "Valid for {0} minutes · single use",
                        FallbackHint: "Button not working? Copy this link into your browser:",
                        Tagline: "Community tutorials for modding Plants vs. Zombies: Fusion with BepInEx, CustomizeLib and C#.",
                        Note: "This automatic email was sent to {0}. Replies to it are not read.",
                        Copyright: "© {0} Fusion Docs — a fan project, not affiliated with PopCap Games or Electronic Arts. Plants vs. Zombies™ belongs to its respective owners."),
                    Verification: new(
                        Subject: "Account verification",
                        Preheader: "One click to confirm your email and unlock your Fusion Docs account.",
                        Kicker: "Welcome to the garden",
                        Title: "Confirm your email",
                        Lead: "One click and your account is ready to grow.",
                        Body: ["Your Fusion Docs account is almost ready. Confirm your email address to post on the forum, track your progress through the tutorials and share your mods with the community."],
                        Action: "Verify my account",
                        Notice: "Didn't create an account? Just ignore this email: nothing gets activated without this confirmation."),
                    Reset: new(
                        Subject: "Password reset",
                        Preheader: "Choose a new password for your Fusion Docs account. The link expires soon.",
                        Kicker: "Account security",
                        Title: "New password",
                        Lead: "One click and you are back in your garden.",
                        Body:
                        [
                            "We received a request to reset the password of your Fusion Docs account. Click the button below to choose a new one.",
                            "Once it is changed, every session open on your other devices is signed out.",
                        ],
                        Action: "Reset my password",
                        Notice: "Didn't ask for this? You can safely ignore this email: your current password stays unchanged.")),

                ["fr"] = new(
                    new CommonCopy(
                        Greeting: "Bonjour {0},",
                        GreetingAnonymous: "Bonjour,",
                        Validity: "Valable {0} minutes · usage unique",
                        FallbackHint: "Le bouton ne fonctionne pas\u00A0? Copiez ce lien dans votre navigateur\u00A0:",
                        Tagline: "Tutoriels communautaires pour modder Plants vs. Zombies\u00A0: Fusion avec BepInEx, CustomizeLib et C#.",
                        Note: "E-mail automatique envoyé à {0}. Les réponses à ce message ne sont pas lues.",
                        Copyright: "© {0} Fusion Docs — projet fan, non affilié à PopCap Games ou Electronic Arts. Plants vs. Zombies™ appartient à ses propriétaires respectifs."),
                    Verification: new(
                        Subject: "Vérification de votre compte",
                        Preheader: "Un clic pour confirmer votre adresse et activer votre compte Fusion Docs.",
                        Kicker: "Bienvenue au jardin",
                        Title: "Confirmez votre adresse",
                        Lead: "Un clic, et votre compte est prêt à pousser.",
                        Body: ["Votre compte Fusion Docs est presque prêt. Confirmez votre adresse e-mail pour publier sur le forum, suivre votre progression dans les tutoriels et partager vos mods avec la communauté."],
                        Action: "Vérifier mon compte",
                        Notice: "Vous n'avez pas créé de compte\u00A0? Ignorez simplement ce message\u00A0: rien ne sera activé sans cette confirmation."),
                    Reset: new(
                        Subject: "Réinitialisation de mot de passe",
                        Preheader: "Choisissez un nouveau mot de passe pour votre compte Fusion Docs. Le lien expire bientôt.",
                        Kicker: "Sécurité du compte",
                        Title: "Nouveau mot de passe",
                        Lead: "Un clic, et vous retrouvez votre jardin.",
                        Body:
                        [
                            "Une réinitialisation du mot de passe de votre compte Fusion Docs a été demandée. Cliquez sur le bouton ci-dessous pour en choisir un nouveau.",
                            "Une fois le mot de passe changé, toutes les sessions ouvertes sur vos autres appareils sont déconnectées.",
                        ],
                        Action: "Réinitialiser mon mot de passe",
                        Notice: "Vous n'êtes pas à l'origine de cette demande\u00A0? Ignorez ce message\u00A0: votre mot de passe actuel reste inchangé.")),

                ["es"] = new(
                    new CommonCopy(
                        Greeting: "Hola, {0}:",
                        GreetingAnonymous: "Hola:",
                        Validity: "Válido durante {0} minutos · un solo uso",
                        FallbackHint: "¿El botón no funciona? Copia este enlace en tu navegador:",
                        Tagline: "Tutoriales comunitarios para modear Plants vs. Zombies: Fusion con BepInEx, CustomizeLib y C#.",
                        Note: "Correo automático enviado a {0}. Las respuestas a este mensaje no se leen.",
                        Copyright: "© {0} Fusion Docs — proyecto de fans, no afiliado con PopCap Games ni Electronic Arts. Plants vs. Zombies™ pertenece a sus respectivos propietarios."),
                    Verification: new(
                        Subject: "Verificación de tu cuenta",
                        Preheader: "Un clic para confirmar tu correo y activar tu cuenta de Fusion Docs.",
                        Kicker: "Te damos la bienvenida",
                        Title: "Confirma tu correo",
                        Lead: "Un clic y tu cuenta estará lista para crecer.",
                        Body: ["Tu cuenta de Fusion Docs está casi lista. Confirma tu dirección de correo para publicar en el foro, seguir tu progreso en los tutoriales y compartir tus mods con la comunidad."],
                        Action: "Verificar mi cuenta",
                        Notice: "¿No has creado ninguna cuenta? Ignora este correo: no se activará nada sin esta confirmación."),
                    Reset: new(
                        Subject: "Restablecimiento de contraseña",
                        Preheader: "Elige una nueva contraseña para tu cuenta de Fusion Docs. El enlace caduca pronto.",
                        Kicker: "Seguridad de la cuenta",
                        Title: "Nueva contraseña",
                        Lead: "Un clic y vuelves a tu jardín.",
                        Body:
                        [
                            "Hemos recibido una solicitud para restablecer la contraseña de tu cuenta de Fusion Docs. Haz clic en el botón de abajo para elegir una nueva.",
                            "Una vez cambiada, se cerrarán todas las sesiones abiertas en tus otros dispositivos.",
                        ],
                        Action: "Restablecer mi contraseña",
                        Notice: "¿No lo has solicitado tú? Ignora este correo: tu contraseña actual no cambiará.")),

                ["ja"] = new(
                    new CommonCopy(
                        Greeting: "{0} 様",
                        GreetingAnonymous: "こんにちは",
                        Validity: "有効期限 {0} 分・1 回のみ使用可能",
                        FallbackHint: "ボタンが機能しない場合は、次のリンクをブラウザに貼り付けてください：",
                        Tagline: "BepInEx、CustomizeLib、C# で Plants vs. Zombies: Fusion をモッドするためのコミュニティチュートリアル。",
                        Note: "このメールは {0} 宛てに自動送信されています。返信いただいても確認できません。",
                        Copyright: "© {0} Fusion Docs — PopCap Games や Electronic Arts とは無関係のファンプロジェクト。Plants vs. Zombies™ は各権利者に帰属します。"),
                    Verification: new(
                        Subject: "アカウントの確認",
                        Preheader: "ワンクリックでメールアドレスを確認し、Fusion Docs アカウントを有効にしましょう。",
                        Kicker: "庭へようこそ",
                        Title: "メールアドレスの確認",
                        Lead: "ワンクリックで、アカウントの準備が整います。",
                        Body: ["Fusion Docs アカウントの準備はほぼ完了です。メールアドレスを確認すると、フォーラムへの投稿、チュートリアルの進捗の記録、コミュニティとの MOD の共有ができるようになります。"],
                        Action: "アカウントを確認する",
                        Notice: "アカウントを作成した覚えがない場合は、このメールを無視してください。この確認がなければ何も有効になりません。"),
                    Reset: new(
                        Subject: "パスワードの再設定",
                        Preheader: "Fusion Docs アカウントの新しいパスワードを設定してください。リンクの有効期限はまもなく切れます。",
                        Kicker: "アカウントのセキュリティ",
                        Title: "新しいパスワード",
                        Lead: "ワンクリックで、あなたの庭に戻れます。",
                        Body:
                        [
                            "Fusion Docs アカウントのパスワード再設定のリクエストを受け付けました。下のボタンをクリックして、新しいパスワードを設定してください。",
                            "パスワードを変更すると、他の端末で開いているすべてのセッションからログアウトされます。",
                        ],
                        Action: "パスワードを再設定する",
                        Notice: "このリクエストに心当たりがない場合は、このメールを無視してください。現在のパスワードは変更されません。")),

                ["ko"] = new(
                    new CommonCopy(
                        Greeting: "안녕하세요 {0}님,",
                        GreetingAnonymous: "안녕하세요,",
                        Validity: "{0}분간 유효 · 1회용",
                        FallbackHint: "버튼이 작동하지 않나요? 아래 링크를 브라우저에 붙여 넣으세요:",
                        Tagline: "BepInEx, CustomizeLib, C#으로 Plants vs. Zombies: Fusion을 모딩하는 커뮤니티 튜토리얼.",
                        Note: "이 메일은 {0}(으)로 자동 발송되었습니다. 이 메일에 회신해도 확인되지 않습니다.",
                        Copyright: "© {0} Fusion Docs — PopCap Games 또는 Electronic Arts와 무관한 팬 프로젝트. Plants vs. Zombies™는 각 권리자에게 귀속됩니다."),
                    Verification: new(
                        Subject: "계정 확인",
                        Preheader: "클릭 한 번으로 이메일을 확인하고 Fusion Docs 계정을 활성화하세요.",
                        Kicker: "정원에 오신 것을 환영합니다",
                        Title: "이메일 주소 확인",
                        Lead: "클릭 한 번이면 계정이 자랄 준비가 끝납니다.",
                        Body: ["Fusion Docs 계정이 거의 준비되었습니다. 이메일 주소를 확인하면 포럼에 글을 올리고, 튜토리얼 진행 상황을 기록하고, 커뮤니티와 모드를 공유할 수 있습니다."],
                        Action: "계정 확인",
                        Notice: "계정을 만든 적이 없나요? 이 메일은 무시하셔도 됩니다. 이 확인 없이는 아무것도 활성화되지 않습니다."),
                    Reset: new(
                        Subject: "비밀번호 재설정",
                        Preheader: "Fusion Docs 계정의 새 비밀번호를 설정하세요. 링크는 곧 만료됩니다.",
                        Kicker: "계정 보안",
                        Title: "새 비밀번호",
                        Lead: "클릭 한 번으로 정원에 돌아오세요.",
                        Body:
                        [
                            "Fusion Docs 계정의 비밀번호 재설정 요청을 받았습니다. 아래 버튼을 클릭해 새 비밀번호를 설정하세요.",
                            "비밀번호를 변경하면 다른 기기에서 열려 있는 모든 세션이 로그아웃됩니다.",
                        ],
                        Action: "비밀번호 재설정",
                        Notice: "요청하지 않으셨나요? 이 메일은 무시하셔도 됩니다. 현재 비밀번호는 그대로 유지됩니다.")),

                ["uk"] = new(
                    new CommonCopy(
                        Greeting: "Вітаємо, {0}!",
                        GreetingAnonymous: "Вітаємо!",
                        Validity: "Дійсне {0} хвилин · одноразове",
                        FallbackHint: "Кнопка не працює? Скопіюйте це посилання в браузер:",
                        Tagline: "Спільнотні туторіали для моддингу Plants vs. Zombies: Fusion з BepInEx, CustomizeLib та C#.",
                        Note: "Автоматичний лист надіслано на {0}. Відповіді на нього не читаються.",
                        Copyright: "© {0} Fusion Docs — фан-проєкт, не пов'язаний з PopCap Games або Electronic Arts. Plants vs. Zombies™ належить відповідним власникам."),
                    Verification: new(
                        Subject: "Підтвердження облікового запису",
                        Preheader: "Один клік, щоб підтвердити адресу та активувати обліковий запис Fusion Docs.",
                        Kicker: "Ласкаво просимо до саду",
                        Title: "Підтвердьте адресу",
                        Lead: "Один клік — і ваш обліковий запис готовий рости.",
                        Body: ["Ваш обліковий запис Fusion Docs майже готовий. Підтвердьте адресу електронної пошти, щоб публікувати на форумі, відстежувати прогрес у туторіалах і ділитися модами зі спільнотою."],
                        Action: "Підтвердити обліковий запис",
                        Notice: "Не створювали облікового запису? Просто проігноруйте цей лист: без підтвердження нічого не буде активовано."),
                    Reset: new(
                        Subject: "Скидання пароля",
                        Preheader: "Виберіть новий пароль для облікового запису Fusion Docs. Посилання скоро стане недійсним.",
                        Kicker: "Безпека облікового запису",
                        Title: "Новий пароль",
                        Lead: "Один клік — і ви знову у своєму саду.",
                        Body:
                        [
                            "Ми отримали запит на скидання пароля вашого облікового запису Fusion Docs. Натисніть кнопку нижче, щоб вибрати новий.",
                            "Після зміни пароля всі сесії, відкриті на інших пристроях, буде завершено.",
                        ],
                        Action: "Скинути пароль",
                        Notice: "Не надсилали цей запит? Проігноруйте лист: ваш поточний пароль залишиться без змін.")),

                ["vi"] = new(
                    new CommonCopy(
                        Greeting: "Xin chào {0},",
                        GreetingAnonymous: "Xin chào,",
                        Validity: "Có hiệu lực trong {0} phút · chỉ dùng một lần",
                        FallbackHint: "Nút không hoạt động? Hãy sao chép liên kết này vào trình duyệt:",
                        Tagline: "Hướng dẫn cộng đồng để mod Plants vs. Zombies: Fusion với BepInEx, CustomizeLib và C#.",
                        Note: "Email tự động được gửi đến {0}. Thư trả lời sẽ không được đọc.",
                        Copyright: "© {0} Fusion Docs — dự án fan, không liên kết với PopCap Games hay Electronic Arts. Plants vs. Zombies™ thuộc về chủ sở hữu tương ứng."),
                    Verification: new(
                        Subject: "Xác minh tài khoản",
                        Preheader: "Chỉ một cú nhấp để xác nhận email và kích hoạt tài khoản Fusion Docs của bạn.",
                        Kicker: "Chào mừng đến khu vườn",
                        Title: "Xác nhận email của bạn",
                        Lead: "Một cú nhấp và tài khoản của bạn đã sẵn sàng phát triển.",
                        Body: ["Tài khoản Fusion Docs của bạn gần như đã sẵn sàng. Hãy xác nhận địa chỉ email để đăng bài trên diễn đàn, theo dõi tiến độ trong các hướng dẫn và chia sẻ mod với cộng đồng."],
                        Action: "Xác minh tài khoản",
                        Notice: "Bạn không tạo tài khoản? Hãy bỏ qua email này: không có gì được kích hoạt nếu thiếu bước xác nhận này."),
                    Reset: new(
                        Subject: "Đặt lại mật khẩu",
                        Preheader: "Chọn mật khẩu mới cho tài khoản Fusion Docs của bạn. Liên kết sắp hết hạn.",
                        Kicker: "Bảo mật tài khoản",
                        Title: "Mật khẩu mới",
                        Lead: "Một cú nhấp để quay lại khu vườn của bạn.",
                        Body:
                        [
                            "Chúng tôi đã nhận được yêu cầu đặt lại mật khẩu cho tài khoản Fusion Docs của bạn. Nhấp vào nút bên dưới để chọn mật khẩu mới.",
                            "Sau khi đổi mật khẩu, mọi phiên đang mở trên các thiết bị khác của bạn sẽ bị đăng xuất.",
                        ],
                        Action: "Đặt lại mật khẩu",
                        Notice: "Bạn không yêu cầu điều này? Hãy bỏ qua email: mật khẩu hiện tại của bạn vẫn giữ nguyên.")),

                ["zh-Hans"] = new(
                    new CommonCopy(
                        Greeting: "{0}，您好：",
                        GreetingAnonymous: "您好：",
                        Validity: "{0} 分钟内有效 · 仅限使用一次",
                        FallbackHint: "按钮无法使用？请将此链接复制到浏览器中打开：",
                        Tagline: "使用 BepInEx、CustomizeLib 和 C# 模组 Plants vs. Zombies: Fusion 的社区教程。",
                        Note: "此邮件由系统自动发送至 {0}，回复不会被查看。",
                        Copyright: "© {0} Fusion Docs — 粉丝项目，与 PopCap Games 或 Electronic Arts 无关。Plants vs. Zombies™ 归其各自所有者所有。"),
                    Verification: new(
                        Subject: "账户验证",
                        Preheader: "只需点击一次，即可确认邮箱并激活您的 Fusion Docs 账户。",
                        Kicker: "欢迎来到花园",
                        Title: "确认您的邮箱",
                        Lead: "点击一下，您的账户即可开始成长。",
                        Body: ["您的 Fusion Docs 账户即将就绪。确认邮箱地址后，您即可在论坛发帖、记录教程学习进度，并与社区分享您的模组。"],
                        Action: "验证我的账户",
                        Notice: "没有创建过账户？请忽略此邮件：未经此确认，不会激活任何内容。"),
                    Reset: new(
                        Subject: "重置密码",
                        Preheader: "为您的 Fusion Docs 账户设置新密码。链接即将失效。",
                        Kicker: "账户安全",
                        Title: "新密码",
                        Lead: "点击一下，即可回到您的花园。",
                        Body:
                        [
                            "我们收到了重置您 Fusion Docs 账户密码的请求。请点击下方按钮设置新密码。",
                            "密码更改后，您在其他设备上的所有会话都将被登出。",
                        ],
                        Action: "重置我的密码",
                        Notice: "不是您本人操作？请忽略此邮件：您当前的密码不会改变。")),
            };
    }
}
