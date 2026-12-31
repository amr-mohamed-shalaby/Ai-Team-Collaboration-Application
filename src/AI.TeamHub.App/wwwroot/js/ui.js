window.teamHubUi = {
    // Applies language, direction and theme to <html>. Returns true when the resolved theme is dark.
    apply: function (theme, language) {
        const dark = theme === 'dark' || (theme === 'system' && window.matchMedia('(prefers-color-scheme: dark)').matches);
        const root = document.documentElement;
        root.lang = language;
        root.dir = language === 'ar' ? 'rtl' : 'ltr';
        root.dataset.theme = dark ? 'dark' : 'light';
        return dark;
    }
};
