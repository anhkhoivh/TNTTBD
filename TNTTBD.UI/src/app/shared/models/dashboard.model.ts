import { FullName, IsoDate } from './common.model';
import { CelebrationMemberType, CelebrationType } from '../enums';

export interface DashboardClass {
  id: string;
  className: string;
}

export interface DashboardTotals {
  youth: number;
  catechists: number;
  classes: number;
  years: number;
}

export interface DashboardCelebration {
  memberId: string;
  memberType: CelebrationMemberType;
  fullName: FullName;
  celebrationType: CelebrationType;
  saintName?: string | null;
  date: IsoDate;
  isToday: boolean;
  isSelf: boolean;
  className?: string | null;
}

export interface DashboardSummary {
  currentYearTitle: string;
  currentYearTheme?: string | null;
  myClasses: DashboardClass[];
  celebrations: DashboardCelebration[];
  totals?: DashboardTotals | null;
}

export interface CatechistCurrentClass {
  classId: string;
  className: string;
  catechismYearId: string;
  catechismYearTitle: string;
}
