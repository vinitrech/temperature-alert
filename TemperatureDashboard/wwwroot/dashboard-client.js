window.dashboardClient = {
    getUtcOffsetMinutes: function () {
        return -new Date().getTimezoneOffset();
    }
};
