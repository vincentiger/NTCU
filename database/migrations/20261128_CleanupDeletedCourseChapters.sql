SET XACT_ABORT ON;
BEGIN TRANSACTION;
-- Only courses explicitly deleted through the delete endpoint; stopped courses are retained.
IF EXISTS (SELECT 1 FROM CourseVideos v JOIN Courses c ON c.Id=v.CourseId WHERE c.Archived=1 AND EXISTS (SELECT 1 FROM PipelineAudits a WHERE a.CourseId=c.Id AND a.Action='course.deleted'))
 THROW 50001, 'Deleted courses still have video links; investigate before cleanup.', 1;
DELETE ch FROM CourseChapters ch JOIN Courses c ON c.Id=ch.CourseId
WHERE c.Archived=1 AND EXISTS (SELECT 1 FROM PipelineAudits a WHERE a.CourseId=c.Id AND a.Action='course.deleted');
SELECT @@ROWCOUNT AS RemovedChapters;
COMMIT;
