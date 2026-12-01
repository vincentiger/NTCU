function Get-CourseMediaRoot {
 param([Parameter(Mandatory)][string]$Root)
 $marker=Join-Path $Root 'var/course-media-migrated.json'
 if(Test-Path -LiteralPath $marker){
  $destination=Join-Path $Root 'videos/course'
  if(!(Test-Path -LiteralPath $destination -PathType Container)){throw 'Migrated course media directory is missing.'}
  return [IO.Path]::GetFullPath($destination)
 }
 # Remain on the existing storage until the stopped-service copy is verified.
 return [IO.Path]::GetFullPath((Join-Path $Root 'var/media'))
}
