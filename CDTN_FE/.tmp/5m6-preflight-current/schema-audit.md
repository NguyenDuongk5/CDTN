# Database schema audit

- Generated (UTC): `2026-12-10T06:22:08.2878513Z`
- Target: `server=localhost;port=3306;database=cdtn_faculty_test_20261101155931`
- MySQL: `8.0.41`
- Database charset/collation: `utf8mb4` / `utf8mb4_0900_ai_ci`
- EF tables / database tables: `20` / `20`

## Object totals

| Source | Tables | Columns | PK | FK | Indexes | Unique indexes | Checks | Generated columns | Migrations |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| EF runtime | 20 | 206 | 20 | 45 | 73 | 24 | 8 | 7 | 9 |
| Migration snapshot | 20 | 206 | 20 | 45 | 73 | 24 | 8 | 7 | 9 |
| MySQL | 20 | 206 | 20 | 45 | 73 | 24 | 8 | 7 | 9 |

## Summary

| Comparison | Match | Missing | Extra | Different | Unknown | Overall |
|---|---:|---:|---:|---:|---:|---|
| EF runtime vs MySQL | 2042 | 0 | 0 | 0 | 73 | MATCH |
| EF migration snapshot vs MySQL | 2042 | 0 | 0 | 0 | 73 | MATCH |
| EF runtime vs snapshot | 2033 | 0 | 0 | 0 | 73 | MATCH |

## Migration history

| Migration | Expected version | Applied version | Result |
|---|---|---|---|
| `20261021143402_InitialCreate` | `8.0.32` | `8.0.32` | MATCH |
| `20261101154649_AddFaculties` | `8.0.32` | `8.0.32` | MATCH |
| `20261101161241_AddTopicPeriods` | `8.0.32` | `8.0.32` | MATCH |
| `20261103102831_AddTopicClassFaculty` | `8.0.32` | `8.0.32` | MATCH |
| `20261105175837_AddTopicDetails` | `8.0.32` | `8.0.32` | MATCH |
| `20261106070554_AllowTopicRequestWithoutGroup` | `8.0.32` | `8.0.32` | MATCH |
| `20261106072831_AddProposalObjective` | `8.0.32` | `8.0.32` | MATCH |
| `20261112150304_AddReservationDeadlines` | `8.0.32` | `8.0.32` | MATCH |
| `20261116083055_AddReservationReminderMarker` | `8.0.32` | `8.0.32` | MATCH |

## EF runtime vs MySQL differences

| Result | Component | Path | Expected | Actual | Note |
|---|---|---|---|---|---|
| UNKNOWN | TABLE | `audit_logs.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `audit_logs.fk_audit_logs_users_actor_user_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `class_students.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `class_students.fk_class_students_students_student_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `class_students.fk_class_students_topic_classes_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `class_students.fk_class_students_users_added_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `class_students.fk_class_students_users_removed_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `faculties.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | TABLE | `lecturer_group_members.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `lecturer_group_members.fk_lecturer_group_members_lecturer_groups_group_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `lecturer_group_members.fk_lecturer_group_members_lecturers_lecturer_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `lecturer_group_members.fk_lecturer_group_members_users_assigned_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `lecturer_groups.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `lecturer_groups.fk_lecturer_groups_topic_classes_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `lecturer_groups.fk_lecturer_groups_users_created_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `lecturers.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `lecturers.fk_lecturers_users_user_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `notifications.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `notifications.fk_notifications_users_user_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `period_members.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `period_members.fk_period_members_topic_periods_period_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `period_members.fk_period_members_users_user_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `progress_updates.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `progress_updates.fk_progress_updates_topic_assignments_assignment_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `progress_updates.fk_progress_updates_users_created_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `refresh_tokens.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `refresh_tokens.fk_refresh_tokens_users_user_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `student_group_invitations.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `student_group_invitations.fk_student_group_invitations_class_students_class_id_invited_st.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_group_invitations.fk_student_group_invitations_student_groups_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_group_invitations.fk_student_group_invitations_students_invited_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `student_group_members.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `student_group_members.fk_student_group_members_class_students_class_id_student_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_group_members.fk_student_group_members_student_groups_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `student_groups.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `student_groups.fk_student_groups_class_students_class_id_leader_student_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_groups.fk_student_groups_students_leader_student_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_groups.fk_student_groups_topic_classes_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `students.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `students.fk_students_users_user_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `topic_assignments.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_student_groups_student_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_topic_requests_request_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_topics_topic_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_users_assigned_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_users_unassigned_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | CHECK | `topic_assignments.ck_topic_assignments_unassign_reason.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | TABLE | `topic_classes.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topic_classes.fk_topic_classes_faculties_faculty_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_classes.fk_topic_classes_lecturers_main_lecturer_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_classes.fk_topic_classes_users_created_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | CHECK | `topic_classes.ck_topic_classes_max_group_size.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | CHECK | `topic_classes.ck_topic_classes_min_group_size.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | CHECK | `topic_classes.ck_topic_classes_registration_period.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | CHECK | `topic_classes.ck_topic_classes_reservation_duration.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | TABLE | `topic_periods.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topic_periods.fk_topic_periods_faculties_faculty_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_periods.fk_topic_periods_users_owner_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | CHECK | `topic_periods.ck_topic_periods_dates.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | CHECK | `topic_periods.ck_topic_periods_max_member.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | TABLE | `topic_requests.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_lecturer_groups_lecturer_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_student_groups_student_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_topics_topic_id_lecturer_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_users_reviewed_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_users_submitted_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | CHECK | `topic_requests.ck_topic_requests_proposal_title.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | TABLE | `topics.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topics.fk_topics_lecturer_groups_lecturer_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topics.fk_topics_lecturers_supervisor_lecturer_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topics.fk_topics_users_created_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `users.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `users.fk_users_faculties_faculty_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |

## EF migration snapshot vs MySQL differences

| Result | Component | Path | Expected | Actual | Note |
|---|---|---|---|---|---|
| UNKNOWN | TABLE | `audit_logs.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `audit_logs.fk_audit_logs_users_actor_user_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `class_students.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `class_students.fk_class_students_students_student_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `class_students.fk_class_students_topic_classes_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `class_students.fk_class_students_users_added_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `class_students.fk_class_students_users_removed_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `faculties.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | TABLE | `lecturer_group_members.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `lecturer_group_members.fk_lecturer_group_members_lecturer_groups_group_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `lecturer_group_members.fk_lecturer_group_members_lecturers_lecturer_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `lecturer_group_members.fk_lecturer_group_members_users_assigned_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `lecturer_groups.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `lecturer_groups.fk_lecturer_groups_topic_classes_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `lecturer_groups.fk_lecturer_groups_users_created_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `lecturers.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `lecturers.fk_lecturers_users_user_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `notifications.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `notifications.fk_notifications_users_user_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `period_members.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `period_members.fk_period_members_topic_periods_period_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `period_members.fk_period_members_users_user_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `progress_updates.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `progress_updates.fk_progress_updates_topic_assignments_assignment_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `progress_updates.fk_progress_updates_users_created_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `refresh_tokens.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `refresh_tokens.fk_refresh_tokens_users_user_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `student_group_invitations.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `student_group_invitations.fk_student_group_invitations_class_students_class_id_invited_st.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_group_invitations.fk_student_group_invitations_student_groups_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_group_invitations.fk_student_group_invitations_students_invited_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `student_group_members.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `student_group_members.fk_student_group_members_class_students_class_id_student_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_group_members.fk_student_group_members_student_groups_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `student_groups.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `student_groups.fk_student_groups_class_students_class_id_leader_student_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_groups.fk_student_groups_students_leader_student_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_groups.fk_student_groups_topic_classes_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `students.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `students.fk_students_users_user_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `topic_assignments.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_student_groups_student_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_topic_requests_request_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_topics_topic_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_users_assigned_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_users_unassigned_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | CHECK | `topic_assignments.ck_topic_assignments_unassign_reason.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | TABLE | `topic_classes.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topic_classes.fk_topic_classes_faculties_faculty_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_classes.fk_topic_classes_lecturers_main_lecturer_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_classes.fk_topic_classes_users_created_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | CHECK | `topic_classes.ck_topic_classes_max_group_size.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | CHECK | `topic_classes.ck_topic_classes_min_group_size.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | CHECK | `topic_classes.ck_topic_classes_registration_period.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | CHECK | `topic_classes.ck_topic_classes_reservation_duration.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | TABLE | `topic_periods.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topic_periods.fk_topic_periods_faculties_faculty_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_periods.fk_topic_periods_users_owner_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | CHECK | `topic_periods.ck_topic_periods_dates.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | CHECK | `topic_periods.ck_topic_periods_max_member.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | TABLE | `topic_requests.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_lecturer_groups_lecturer_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_student_groups_student_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_topics_topic_id_lecturer_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_users_reviewed_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_users_submitted_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | CHECK | `topic_requests.ck_topic_requests_proposal_title.enforced` | `—` | `True` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | TABLE | `topics.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topics.fk_topics_lecturer_groups_lecturer_group_id_class_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topics.fk_topics_lecturers_supervisor_lecturer_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topics.fk_topics_users_created_by_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `users.engine` | `—` | `InnoDB` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `users.fk_users_faculties_faculty_id.onUpdate` | `—` | `NO ACTION` | EF Core metadata does not expose a portable ON UPDATE action. |

## EF runtime vs migration snapshot differences

| Result | Component | Path | Expected | Actual | Note |
|---|---|---|---|---|---|
| UNKNOWN | TABLE | `audit_logs.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `audit_logs.fk_audit_logs_users_actor_user_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `class_students.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `class_students.fk_class_students_students_student_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `class_students.fk_class_students_topic_classes_class_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `class_students.fk_class_students_users_added_by_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `class_students.fk_class_students_users_removed_by_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `faculties.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | TABLE | `lecturer_group_members.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `lecturer_group_members.fk_lecturer_group_members_lecturer_groups_group_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `lecturer_group_members.fk_lecturer_group_members_lecturers_lecturer_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `lecturer_group_members.fk_lecturer_group_members_users_assigned_by_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `lecturer_groups.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `lecturer_groups.fk_lecturer_groups_topic_classes_class_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `lecturer_groups.fk_lecturer_groups_users_created_by_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `lecturers.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `lecturers.fk_lecturers_users_user_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `notifications.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `notifications.fk_notifications_users_user_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `period_members.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `period_members.fk_period_members_topic_periods_period_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `period_members.fk_period_members_users_user_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `progress_updates.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `progress_updates.fk_progress_updates_topic_assignments_assignment_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `progress_updates.fk_progress_updates_users_created_by_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `refresh_tokens.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `refresh_tokens.fk_refresh_tokens_users_user_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `student_group_invitations.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `student_group_invitations.fk_student_group_invitations_class_students_class_id_invited_st.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_group_invitations.fk_student_group_invitations_student_groups_group_id_class_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_group_invitations.fk_student_group_invitations_students_invited_by_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `student_group_members.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `student_group_members.fk_student_group_members_class_students_class_id_student_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_group_members.fk_student_group_members_student_groups_group_id_class_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `student_groups.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `student_groups.fk_student_groups_class_students_class_id_leader_student_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_groups.fk_student_groups_students_leader_student_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `student_groups.fk_student_groups_topic_classes_class_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `students.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `students.fk_students_users_user_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `topic_assignments.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_student_groups_student_group_id_class_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_topic_requests_request_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_topics_topic_id_class_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_users_assigned_by_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_assignments.fk_topic_assignments_users_unassigned_by_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | CHECK | `topic_assignments.ck_topic_assignments_unassign_reason.enforced` | `—` | `—` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | TABLE | `topic_classes.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topic_classes.fk_topic_classes_faculties_faculty_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_classes.fk_topic_classes_lecturers_main_lecturer_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_classes.fk_topic_classes_users_created_by_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | CHECK | `topic_classes.ck_topic_classes_max_group_size.enforced` | `—` | `—` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | CHECK | `topic_classes.ck_topic_classes_min_group_size.enforced` | `—` | `—` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | CHECK | `topic_classes.ck_topic_classes_registration_period.enforced` | `—` | `—` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | CHECK | `topic_classes.ck_topic_classes_reservation_duration.enforced` | `—` | `—` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | TABLE | `topic_periods.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topic_periods.fk_topic_periods_faculties_faculty_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_periods.fk_topic_periods_users_owner_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | CHECK | `topic_periods.ck_topic_periods_dates.enforced` | `—` | `—` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | CHECK | `topic_periods.ck_topic_periods_max_member.enforced` | `—` | `—` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | TABLE | `topic_requests.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_lecturer_groups_lecturer_group_id_class_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_student_groups_student_group_id_class_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_topics_topic_id_lecturer_group_id_class_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_users_reviewed_by_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topic_requests.fk_topic_requests_users_submitted_by_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | CHECK | `topic_requests.ck_topic_requests_proposal_title.enforced` | `—` | `—` | EF Core metadata does not expose MySQL CHECK enforcement state. |
| UNKNOWN | TABLE | `topics.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `topics.fk_topics_lecturer_groups_lecturer_group_id_class_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topics.fk_topics_lecturers_supervisor_lecturer_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | FOREIGN_KEY | `topics.fk_topics_users_created_by_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |
| UNKNOWN | TABLE | `users.engine` | `—` | `—` | EF Core model does not define a portable storage engine. |
| UNKNOWN | FOREIGN_KEY | `users.fk_users_faculties_faculty_id.onUpdate` | `—` | `—` | EF Core metadata does not expose a portable ON UPDATE action. |

## Notes

- `UNKNOWN` means the EF relational model has no portable metadata for a MySQL-only property; it is not automatically a schema error.
- The audit is read-only. Every database command is guarded to start with `SELECT`.
