package com.michelslab.michelslife

import java.security.MessageDigest
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.temporal.ChronoUnit

/**
 * Pure, device-independent safety rules for opt-in Google Calendar mission
 * publishing. No Android, Google account, storage or UI side effects.
 * The read-only and user-confirmed write routes have separate permissions.
 */
internal object CalendarSyncRules {
    const val EVENTS_SCOPE = "https://www.googleapis.com/auth/calendar.events"
    const val READ_SCOPE = "https://www.googleapis.com/auth/calendar.events.readonly"
    const val OWNER_KEY = "michelsLifeOwner"
    const val OWNER_VALUE = "michels-life"
    const val MISSION_KEY = "michelsLifeMissionId"
    private const val MAX_ID_LENGTH = 180
    private const val MAX_TITLE_LENGTH = 500

    data class ManagedRemote(val id: String, val properties: Map<String, String>)
    enum class Operation { CREATE, UPDATE }

    fun missionId(value: String): String {
        require(value.isNotBlank() && value.length <= MAX_ID_LENGTH) { "Invalid mission identifier." }
        require(value == value.trim() && value.none { it.isISOControl() }) { "Invalid mission identifier." }
        return value
    }

    fun eventId(mission: String): String {
        val digest = MessageDigest.getInstance("SHA-256")
            .digest(missionId(mission).toByteArray(Charsets.UTF_8))
        // Google's supplied event IDs accept 0-9 and a-v. Hex is a strict subset.
        return "mlv" + digest.joinToString("") { "%02x".format(it) }
    }

    fun title(value: String): String {
        require(value.isNotBlank() && value.length <= MAX_TITLE_LENGTH) { "Invalid calendar title." }
        require(value.none { it.isISOControl() && it != '\n' }) { "Invalid calendar title." }
        return value.trim()
    }

    fun owned(properties: Map<String, String>, mission: String): Boolean =
        properties[OWNER_KEY] == OWNER_VALUE &&
            properties[MISSION_KEY] == missionId(mission)

    fun plan(mission: String, matching: List<ManagedRemote>): Pair<Operation, String> {
        missionId(mission)
        require(matching.size <= 1) { "Duplicate managed Calendar events need manual resolution." }
        if (matching.isEmpty()) return Operation.CREATE to eventId(mission)
        val single = matching.single()
        require(owned(single.properties, mission)) { "Refusing to modify a foreign Calendar event." }
        return Operation.UPDATE to providerEventId(single.id)
    }

    fun verifyResponseId(expected: String, actual: String): String {
        require(providerEventId(expected) == providerEventId(actual)) {
            "Google Calendar returned an unexpected event identifier."
        }
        return actual
    }

    // An HTTP 200 error-shaped or truncated object is not an empty Calendar.
    // Google's events.list kind is present without a fields projection.
    // The empty items collection may legitimately be omitted.
    fun pageToken(kind: Any?, hasItems: Boolean, itemsArray: Boolean,
                  hasNext: Boolean, next: Any?): String {
        require(kind == "calendar#events") { "Unexpected Calendar list response." }
        require(!hasItems || itemsArray) { "Invalid Calendar items collection." }
        if (!hasNext) return ""
        require(next is String && next.isNotBlank() && next.length <= 4096 &&
            next.none { it.isISOControl() }) { "Invalid Calendar page token." }
        return next
    }

    fun providerEventId(value: Any?): String {
        require(value is String && value.isNotBlank() && value.length <= 1024 &&
            value == value.trim() && value.none { it.isISOControl() }) {
            "Calendar event has an invalid identifier."
        }
        return value
    }

    fun admitEvent(value: Any?, seen: MutableSet<String>): String {
        val id = providerEventId(value)
        require(seen.add(id)) { "Calendar returned a duplicate event identifier." }
        return id
    }

    private val maxTimedDuration = Duration.ofDays(366)

    fun validateTiming(start: String, end: String, allDay: Boolean) {
        if (allDay) {
            val first = LocalDate.parse(start)
            val last = LocalDate.parse(end)
            require(last.isAfter(first)) { "All-day Calendar end must be exclusive." }
            require(ChronoUnit.DAYS.between(first, last) <= 366) { "Calendar duration is too long." }
        } else {
            // OffsetDateTime demands an explicit UTC offset; never guess device zone.
            val first = OffsetDateTime.parse(start).toInstant()
            val last = OffsetDateTime.parse(end).toInstant()
            require(last.isAfter(first)) { "Calendar event end must follow start." }
            require(Duration.between(first, last) <= maxTimedDuration) { "Calendar duration is too long." }
        }
    }

    fun validateReadWindow(start: String, end: String) {
        val first = Instant.parse(start)
        val last = Instant.parse(end)
        require(last.isAfter(first)) { "Invalid Calendar read window." }
        require(Duration.between(first, last) <= maxTimedDuration) { "Calendar read window is too long." }
    }
}
