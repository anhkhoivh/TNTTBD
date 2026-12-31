import { Component, inject, computed , ChangeDetectionStrategy} from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { toSignal, rxResource } from '@angular/core/rxjs-interop';
import { of, catchError } from 'rxjs';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatListModule } from '@angular/material/list';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { DateLocalePipe } from '../../shared/pipes/date-locale.pipe';
import { FullNamePipe } from '../../shared/pipes/full-name.pipe';
import { AuthService } from '../../core/auth/auth.service';
import { ApiService } from '../../core/services/api.service';
import { ContactDetail, DashboardCelebration, DashboardSummary } from '../../shared/models';
import { CelebrationMemberType, CelebrationType, UserRole } from '../../shared/enums';
import { toIsoDate } from '../../core/form-utils/date-form.util';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [
    CommonModule,
    RouterLink,
    MatCardModule,
    MatIconModule,
    MatButtonModule,
    MatListModule,
    TranslatePipe,
    DateLocalePipe,
    FullNamePipe,
  ],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.scss',

  changeDetection: ChangeDetectionStrategy.OnPush
})
export class Dashboard {
  protected auth = inject(AuthService);
  private api = inject(ApiService);

  protected readonly UserRole = UserRole;
  protected readonly CelebrationType = CelebrationType;
  protected role = computed(() => this.auth.currentUser()?.userRole);
  protected isAdminOrCatechist = computed(() => this.auth.isAdminOrCatechist());

  protected data = toSignal(
    this.api
      .get<DashboardSummary>('/dashboard/summary', { today: toIsoDate(new Date()) })
      .pipe(catchError(() => of(null))),
    { initialValue: null },
  );

  protected celebrations = computed(() => this.data()?.celebrations ?? []);

  protected birthdays = computed(() =>
    this.celebrations().filter((c) => c.celebrationType === CelebrationType.Birthday),
  );

  protected feastDays = computed(() =>
    this.celebrations().filter((c) => c.celebrationType === CelebrationType.PatronSaint),
  );

  protected myCelebrationsToday = computed(() => this.celebrations().filter((c) => c.isSelf && c.isToday));

  protected celebrationLink(c: DashboardCelebration): string {
    return c.memberType === CelebrationMemberType.Catechist ? '/app/catechists/detail' : '/app/youth/detail';
  }

  protected currentYearLabel = computed(() => this.data()?.currentYearTitle ?? '—');

  protected myClasses = computed(() => this.data()?.myClasses ?? []);

  protected adminTotals = computed(() => this.data()?.totals ?? null);

  protected myYouthId = computed(() =>
    this.role() === UserRole.EucharisticYouth ? (this.auth.currentUser()?.eucharisticYouthId ?? null) : null,
  );

  private myContactRes = rxResource<ContactDetail | null, string>({
    params: () =>
      this.role() === UserRole.EucharisticYouthContact ? (this.auth.currentUser()?.contactId ?? '') : '',
    stream: ({ params }) =>
      params ? this.api.get<ContactDetail>('/contacts/detail', { id: params }).pipe(catchError(() => of(null))) : of(null),
  });
  protected myYouths = computed(() => this.myContactRes.value()?.youths ?? []);
}
