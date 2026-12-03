// Unobtrusive client-side validation adapter for FutureOrTodayDateAttribute
if (window.jQuery && jQuery.validator && jQuery.validator.unobtrusive) {
    jQuery.validator.addMethod("futureortoday", function (value) {
        if (!value) {
            return true;
        }
        var selected = new Date(value + "T00:00:00");
        var today = new Date();
        today.setHours(0, 0, 0, 0);
        return selected >= today;
    });
    jQuery.validator.unobtrusive.adapters.addBool("futureortoday");
}
